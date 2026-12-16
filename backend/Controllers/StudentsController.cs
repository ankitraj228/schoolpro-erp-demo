using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/students")]
public class StudentsController(AppDbContext db, AccountEmail mail, PasswordSecrets secrets) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<StudentDto>>> List(int? classId, string? q, int? page, int? pageSize, CancellationToken ct)
    {
        var (current, size) = Paging.Normalize(page, pageSize);
        var query = Filtered(classId, q);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(student => student.RollNumber)
            .Skip((current - 1) * size)
            .Take(size)
            .Select(Map)
            .ToListAsync(ct);

        return new PageResult<StudentDto>(items, total, current, size);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentDetailDto>> Get(int id, CancellationToken ct)
    {
        var student = await Filtered(null, null)
            .Where(item => item.Id == id)
            .Select(Map)
            .FirstOrDefaultAsync(ct);
        if (student is null)
        {
            return NotFound(new { message = "Student not found." });
        }

        var profile = await Filtered(null, null).Where(item => item.Id == id)
            .Select(item => new { item.ParentId, item.DateOfBirth, item.MedicalNotes }).FirstAsync(ct);
        var siblings = await Filtered(null, null).Where(item => item.ParentId == profile.ParentId && item.Id != id)
            .OrderBy(item => item.FullName).Select(Map).ToListAsync(ct);

        var attendance = await db.Attendance.AsNoTracking()
            .Where(row => row.StudentId == id)
            .OrderByDescending(row => row.Date)
            .Take(30)
            .Select(row => new AttendanceDto(row.StudentId, row.Student.FullName, row.Date, row.Status.ToString(), row.PeriodNumber))
            .ToListAsync(ct);

        var fees = await db.Fees.AsNoTracking()
            .Where(fee => fee.StudentId == id)
            .OrderByDescending(fee => fee.DueDate)
            .Take(20)
            .Select(fee => new FeeDto(fee.Id, fee.StudentId, fee.Student.FullName, fee.Description, fee.Amount, fee.DueDate, fee.Status.ToString()))
            .ToListAsync(ct);

        var grades = await db.Grades.AsNoTracking()
            .Where(grade => grade.StudentId == id)
            .OrderBy(grade => grade.Subject)
            .Take(20)
            .Select(grade => new GradeDto(grade.Id, grade.StudentId, grade.Student.FullName, grade.Subject, grade.Term, grade.Score))
            .ToListAsync(ct);

        return new StudentDetailDto(student, attendance, fees, grades, profile.DateOfBirth, profile.MedicalNotes, siblings);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<StudentDto>> Create(CreateStudentRequest request, CancellationToken ct)
    {
        var details = new UpsertStudentRequest(request.FullName, request.RollNumber, request.ClassId,
            request.ParentId ?? 0, request.DateOfBirth, request.MedicalNotes);
        var error = await Validate(details, null, ct, requireParent: false);
        if (error is not null) return error;

        var schoolId = Access.SchoolId(User);
        User? parent = null;
        School? school = null;
        string? invite = null;
        string? link = null;
        if (request.ParentId is int parentId && request.ParentName is null && request.ParentEmail is null)
        {
            if (!await ParentBelongsToSchool(parentId, ct)) return BadRequest(new { message = "Pick a parent account." });
        }
        else
        {
            var name = request.ParentName?.Trim();
            var email = request.ParentEmail?.Trim().ToLowerInvariant();
            if (request.ParentId is not null || name is not { Length: >= 1 and <= 120 } ||
                email is not { Length: >= 1 and <= 160 } ||
                !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
                return BadRequest(new { message = "Enter the parent's full name and a valid email address." });

            parent = await db.Users.SingleOrDefaultAsync(item => item.Email == email, ct);
            if (parent is not null)
            {
                if (!await ParentBelongsToSchool(parent.Id, ct))
                    return Conflict(new { message = "This email is already registered and cannot be linked to a parent at this school." });
                if (!string.Equals(parent.FullName.Trim(), name, StringComparison.Ordinal))
                    return Conflict(new { message = "The parent name must exactly match the existing account for this email." });
                details = details with { ParentId = parent.Id };
            }
            else
            {
                parent = new User { FullName = name, Email = email, Role = UserRole.Parent, RequiresPasswordSetup = true };
                db.SchoolMemberships.Add(new SchoolMembership { SchoolId = schoolId, User = parent, Role = UserRole.Parent });
                if (mail.Enabled)
                {
                    school = await db.Schools.SingleAsync(item => item.Id == schoolId, ct);
                    invite = PasswordSecrets.NewToken();
                    link = mail.SetupLink(school, invite);
                }
            }
        }

        var student = new Student
        {
            FullName = details.FullName.Trim(),
            RollNumber = details.RollNumber.Trim().ToUpperInvariant(),
            ClassId = details.ClassId,
            ParentId = details.ParentId,
            DateOfBirth = details.DateOfBirth,
            MedicalNotes = CleanMedicalNotes(details.MedicalNotes)
        };
        var parentCreated = parent is { Id: 0 };
        if (parentCreated) student.Parent = parent!;
        db.Students.Add(student);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.SaveChangesAsync(ct);
            if (parentCreated && invite is not null && link is not null)
            {
                db.PasswordChallenges.Add(secrets.CreateInvitation(student.ParentId, schoolId, invite));
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException failure) when (failure.InnerException is
            Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 1555 or 2067 } or
            Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { message = "A student or parent with these details was just added. Check the details and try again." });
        }

        var invitationSent = parentCreated && link is not null &&
            await mail.SendInvitation(school!, parent!.Email, UserRole.Parent, link, ct);
        var created = await Project(student.Id, ct);
        return Created($"/api/students/{created.Id}", new
        {
            created.Id, created.FullName, created.RollNumber, created.ClassId, created.ClassName,
            created.ParentId, created.ParentName, parentCreated, invitationSent
        });
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<StudentDto>> Update(int id, UpsertStudentRequest request, CancellationToken ct)
    {
        var student = await db.Students.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (student is null)
        {
            return NotFound(new { message = "Student not found." });
        }

        var error = await Validate(request, id, ct);
        if (error is not null)
        {
            return error;
        }

        student.FullName = request.FullName.Trim();
        student.RollNumber = request.RollNumber.Trim().ToUpperInvariant();
        student.ClassId = request.ClassId;
        student.ParentId = request.ParentId;
        student.DateOfBirth = request.DateOfBirth;
        student.MedicalNotes = CleanMedicalNotes(request.MedicalNotes);
        await db.SaveChangesAsync(ct);
        return await Project(id, ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var student = await db.Students.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (student is null)
        {
            return NotFound(new { message = "Student not found." });
        }

        db.Students.Remove(student);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private IQueryable<Student> Filtered(int? classId, string? q)
    {
        var query = Access.Students(db, User);
        if (classId is > 0)
        {
            query = query.Where(student => student.ClassId == classId);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(student =>
                student.FullName.ToLower().Contains(term) || student.RollNumber.ToLower().Contains(term));
        }

        return query;
    }

    private async Task<ActionResult?> Validate(UpsertStudentRequest request, int? currentId, CancellationToken ct, bool requireParent = true)
    {
        if (request.FullName.Trim().Length is < 1 or > 120 || request.RollNumber.Trim().Length is < 1 or > 20)
        {
            return BadRequest(new { message = "Enter a name up to 120 characters and a roll number up to 20 characters." });
        }
        if (request.MedicalNotes?.Length > 2000)
            return BadRequest(new { message = "Medical notes can be at most 2,000 characters." });
        if (request.DateOfBirth is DateOnly dateOfBirth && dateOfBirth > DateOnly.FromDateTime(DateTime.Today))
            return BadRequest(new { message = "Date of birth cannot be in the future." });

        var roll = request.RollNumber.Trim().ToUpperInvariant();
        if (await db.Students.AnyAsync(student => student.RollNumber == roll && student.Id != currentId, ct))
        {
            return Conflict(new { message = "That roll number is already used." });
        }

        if (!await db.Classes.AnyAsync(item => item.Id == request.ClassId, ct))
        {
            return BadRequest(new { message = "Pick a class." });
        }

        if (requireParent && !await ParentBelongsToSchool(request.ParentId, ct))
            return BadRequest(new { message = "Pick a parent account." });

        return null;
    }

    private Task<bool> ParentBelongsToSchool(int parentId, CancellationToken ct) =>
        db.SchoolMemberships.AsNoTracking().AnyAsync(membership =>
            membership.UserId == parentId && membership.SchoolId == Access.SchoolId(User) &&
            membership.Role == UserRole.Parent && !membership.User.IsPlatformAdmin, ct);

    private Task<StudentDto> Project(int id, CancellationToken ct) =>
        db.Students.AsNoTracking().Where(student => student.Id == id).Select(Map).FirstAsync(ct);

    private static string? CleanMedicalNotes(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static readonly System.Linq.Expressions.Expression<Func<Student, StudentDto>> Map = student =>
        new StudentDto(
            student.Id,
            student.FullName,
            student.RollNumber,
            student.ClassId,
            student.Class.Name + "-" + student.Class.Section,
            student.ParentId,
            student.Parent.FullName);
}
