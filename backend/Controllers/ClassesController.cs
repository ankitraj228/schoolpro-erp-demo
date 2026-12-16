using System.Data;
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
[Route("api/classes")]
public class ClassesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ClassDto>>> List(CancellationToken ct)
    {
        var query = db.Classes.AsNoTracking();
        var role = Access.Role(User);
        var id = Access.Id(User);

        if (role == "Teacher")
        {
            query = query.Where(item => item.TeacherId == id);
        }
        else if (role == "Parent")
        {
            query = query.Where(item => item.Students.Any(student => student.ParentId == id));
        }

        return await query
            .OrderBy(item => item.Name)
            .ThenBy(item => item.Section)
            .Select(item => new ClassDto(
                item.Id,
                item.Name,
                item.Section,
                item.TeacherId,
                item.Teacher.FullName,
                item.Students.Count,
                item.CampusId,
                item.AcademicYearId))
            .ToListAsync(ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ClassDto>> Create(UpsertClassRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Section))
        {
            return BadRequest(new { message = "Name and section are required." });
        }

        var teacher = await db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == request.TeacherId, ct);
        var teacherAssigned = await db.SchoolMemberships.AsNoTracking().AnyAsync(membership =>
            membership.UserId == request.TeacherId &&
            membership.SchoolId == Access.SchoolId(User) &&
            membership.Role == UserRole.Teacher, ct);
        if (teacher is null || !teacherAssigned)
        {
            return BadRequest(new { message = "Pick a teacher account." });
        }

        var campusId = request.CampusId ?? await db.Campuses.Where(item => item.IsActive).Select(item => (int?)item.Id).FirstOrDefaultAsync(ct);
        var yearId = request.AcademicYearId ?? await db.AcademicYears.Where(item => item.IsCurrent).Select(item => (int?)item.Id).FirstOrDefaultAsync(ct);
        if (campusId is int selectedCampusId && !await db.Campuses.AnyAsync(item => item.Id == selectedCampusId && item.IsActive, ct))
            return BadRequest(new { message = "Pick an active campus in this school." });
        if (yearId is int selectedYearId && !await db.AcademicYears.AnyAsync(item => item.Id == selectedYearId, ct))
            return BadRequest(new { message = "Pick an academic year in this school." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await TeacherAlreadyAssigned(request.TeacherId, null, ct)) return TeacherAssignmentConflict();

        var item = new SchoolClass
        {
            Name = request.Name.Trim(),
            Section = request.Section.Trim().ToUpperInvariant(),
            TeacherId = request.TeacherId,
            CampusId = campusId,
            AcademicYearId = yearId
        };
        db.Classes.Add(item);
        if (!await SaveAssignment(transaction, ct)) return TeacherAssignmentConflict();
        return Created($"/api/classes/{item.Id}", new ClassDto(item.Id, item.Name, item.Section, item.TeacherId, teacher.FullName, 0, item.CampusId, item.AcademicYearId));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/teacher")]
    public async Task<ActionResult<ClassDto>> AssignTeacher(int id, AssignClassTeacherRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var classroom = await db.Classes.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (classroom is null) return NotFound(new { message = "Class not found in this school." });

        var schoolId = Access.SchoolId(User);
        var teacherName = await db.SchoolMemberships.AsNoTracking()
            .Where(item => item.SchoolId == schoolId && item.UserId == request.TeacherId &&
                item.Role == UserRole.Teacher && !item.User.IsPlatformAdmin)
            .Select(item => item.User.FullName).SingleOrDefaultAsync(ct);
        if (teacherName is null) return BadRequest(new { message = "Choose a teacher in this school." });

        if (await TeacherAlreadyAssigned(request.TeacherId, id, ct)) return TeacherAssignmentConflict();
        classroom.TeacherId = request.TeacherId;
        if (!await SaveAssignment(transaction, ct)) return TeacherAssignmentConflict();
        var studentCount = await db.Students.CountAsync(item => item.ClassId == id, ct);
        return new ClassDto(classroom.Id, classroom.Name, classroom.Section, classroom.TeacherId, teacherName,
            studentCount, classroom.CampusId, classroom.AcademicYearId);
    }

    private Task<bool> TeacherAlreadyAssigned(int teacherId, int? exceptClassId, CancellationToken ct) =>
        db.Classes.AnyAsync(item => item.TeacherId == teacherId && (!exceptClassId.HasValue || item.Id != exceptClassId.Value), ct);

    private async Task<bool> SaveAssignment(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return true;
        }
        catch (Exception error) when (error is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure } ||
            error is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure } })
        {
            return false;
        }
    }

    private ConflictObjectResult TeacherAssignmentConflict() =>
        Conflict(new { message = "A teacher can be the class teacher for only one class section. Choose an unassigned teacher or replace their current assignment first." });
}
