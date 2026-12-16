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
[Route("api/dashboard")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(CancellationToken ct)
    {
        var students = Access.Students(db, User);
        var ids = students.Select(student => student.Id);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var role = Access.Role(User);
        var userId = Access.Id(User);

        var studentCount = await students.CountAsync(ct);
        var classCount = role switch
        {
            "Teacher" => await db.Classes.CountAsync(item => item.TeacherId == userId, ct),
            "Parent" => await students.Select(student => student.ClassId).Distinct().CountAsync(ct),
            _ => await db.Classes.CountAsync(ct)
        };
        var pending = await db.Fees.CountAsync(fee => fee.Status == FeeStatus.Pending && ids.Contains(fee.StudentId), ct);
        var absent = await db.Attendance.CountAsync(
            row => row.Date == today && row.Status == AttendanceStatus.Absent && ids.Contains(row.StudentId),
            ct);

        var children = role == "Parent"
            ? await students.OrderBy(student => student.FullName).Take(20).Select(student => new StudentDto(
                student.Id,
                student.FullName,
                student.RollNumber,
                student.ClassId,
                student.Class.Name + "-" + student.Class.Section,
                student.ParentId,
                student.Parent.FullName)).ToListAsync(ct)
            : [];

        return new DashboardDto(studentCount, classCount, pending, absent, children);
    }
}
