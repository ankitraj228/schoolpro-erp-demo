using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[Authorize(Roles = "Admin,Teacher")]
[ApiController]
[Route("api/attendance")]
public class AttendanceController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RosterRowDto>>> List(int classId, DateOnly date, int periodNumber = 0, CancellationToken ct = default)
    {
        if (classId <= 0 || periodNumber is < 0 or > 16)
        {
            return BadRequest(new { message = "Choose a valid class and period (0 for daily attendance, 1–16 for a lesson)." });
        }

        if (!await CanAccessClass(classId, ct))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not teach this class." });
        }

        return await db.Students.AsNoTracking()
            .Where(student => student.ClassId == classId)
            .OrderBy(student => student.RollNumber)
            .Take(40)
            .Select(student => new RosterRowDto(
                student.Id,
                student.FullName,
                student.RollNumber,
                db.Attendance
                    .Where(row => row.StudentId == student.Id && row.Date == date && row.PeriodNumber == periodNumber)
                    .Select(row => row.Status.ToString())
                    .FirstOrDefault(), periodNumber))
            .ToListAsync(ct);
    }

    [Authorize(Roles = "Teacher")]
    [HttpPost]
    public async Task<IActionResult> Save(SaveAttendanceRequest request, CancellationToken ct)
    {
        if (request.Records is null || request.Records.Count == 0)
        {
            return BadRequest(new { message = "Add at least one attendance row." });
        }

        if (request.PeriodNumber is < 0 or > 16)
            return BadRequest(new { message = "Period must be 0 (daily) or between 1 and 16." });

        if (request.Records.Count > 40)
        {
            return BadRequest(new { message = "Submit at most 40 students at a time." });
        }

        if (!await db.Classes.AnyAsync(item => item.Id == request.ClassId && item.TeacherId == Access.Id(User), ct))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not teach this class." });
        }

        var studentIds = request.Records.Select(row => row.StudentId).Distinct().ToList();
        if (studentIds.Count != request.Records.Count)
        {
            return BadRequest(new { message = "Duplicate student in the submission." });
        }

        foreach (var row in request.Records)
        {
            if (!Enum.IsDefined(row.Status))
            {
                return BadRequest(new { message = "Status must be Present, Absent, or Late." });
            }
        }

        var allowed = await db.Students
            .Where(student => student.ClassId == request.ClassId && studentIds.Contains(student.Id))
            .Select(student => student.Id)
            .ToListAsync(ct);
        if (allowed.Count != studentIds.Count)
        {
            return BadRequest(new { message = "One or more students are not in this class." });
        }

        var existing = await db.Attendance
            .Where(row => row.Date == request.Date && row.PeriodNumber == request.PeriodNumber && studentIds.Contains(row.StudentId))
            .ToListAsync(ct);
        var marker = Access.Id(User);

        foreach (var row in request.Records)
        {
            var current = existing.FirstOrDefault(item => item.StudentId == row.StudentId);
            if (current is null)
            {
                db.Attendance.Add(new Attendance
                {
                    StudentId = row.StudentId,
                    Date = request.Date,
                    PeriodNumber = request.PeriodNumber,
                    Status = row.Status,
                    MarkedById = marker
                });
            }
            else
            {
                current.Status = row.Status;
                current.PeriodNumber = request.PeriodNumber;
                current.MarkedById = marker;
            }
        }

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<bool> CanAccessClass(int classId, CancellationToken ct)
    {
        if (Access.Role(User) == "Admin")
        {
            return await db.Classes.AnyAsync(item => item.Id == classId, ct);
        }

        var id = Access.Id(User);
        return await db.Classes.AnyAsync(item => item.Id == classId && item.TeacherId == id, ct);
    }
}
