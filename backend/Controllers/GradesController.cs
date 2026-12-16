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
[Route("api/grades")]
public class GradesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<GradeDto>>> List(int? studentId, CancellationToken ct)
    {
        var visible = Access.Students(db, User).Select(student => student.Id);
        var query = db.Grades.AsNoTracking().Where(grade => visible.Contains(grade.StudentId));
        if (studentId is > 0)
        {
            query = query.Where(grade => grade.StudentId == studentId);
        }

        return await query
            .OrderBy(grade => grade.Student.FullName)
            .ThenBy(grade => grade.Subject)
            .Take(50)
            .Select(grade => new GradeDto(
                grade.Id,
                grade.StudentId,
                grade.Student.FullName,
                grade.Subject,
                grade.Term,
                grade.Score))
            .ToListAsync(ct);
    }

    [Authorize(Roles = "Admin,Teacher")]
    [HttpPost]
    public async Task<ActionResult<GradeDto>> Create(CreateGradeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Term))
        {
            return BadRequest(new { message = "Subject and term are required." });
        }

        if (request.Score is < 0 or > 100)
        {
            return BadRequest(new { message = "Score must be between 0 and 100." });
        }

        var visible = await Access.Students(db, User).AnyAsync(student => student.Id == request.StudentId, ct);
        if (!visible)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You cannot record a grade for this student." });
        }

        var student = await db.Students.AsNoTracking().FirstAsync(item => item.Id == request.StudentId, ct);
        var subject = request.Subject.Trim();
        var term = request.Term.Trim();
        var existing = await db.Grades.FirstOrDefaultAsync(
            grade => grade.StudentId == request.StudentId && grade.Subject == subject && grade.Term == term,
            ct);

        if (existing is null)
        {
            existing = new Grade
            {
                StudentId = request.StudentId,
                Subject = subject,
                Term = term,
                Score = request.Score,
                RecordedById = Access.Id(User)
            };
            db.Grades.Add(existing);
        }
        else
        {
            existing.Score = request.Score;
            existing.RecordedById = Access.Id(User);
        }

        await db.SaveChangesAsync(ct);
        return new GradeDto(existing.Id, existing.StudentId, student.FullName, existing.Subject, existing.Term, existing.Score);
    }
}
