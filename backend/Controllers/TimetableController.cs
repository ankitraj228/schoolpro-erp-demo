using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[Authorize(Roles = "Admin,Teacher,Parent")]
[ApiController]
[Route("api/timetable")]
public class TimetableController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<TimetableSlotDto>>> List(int? classId, DayOfWeek? day, CancellationToken ct)
    {
        var query = db.TimetableSlots.AsNoTracking();
        if (Access.Role(User) == "Teacher") query = query.Where(item => item.TeacherId == Access.Id(User));
        else if (Access.Role(User) == "Parent")
        {
            var classIds = Access.Students(db, User).Select(student => student.ClassId);
            query = query.Where(item => classIds.Contains(item.ClassId));
        }
        if (classId is > 0) query = query.Where(item => item.ClassId == classId);
        if (day is not null) query = query.Where(item => item.DayOfWeek == day);

        return await query.OrderBy(item => item.DayOfWeek).ThenBy(item => item.StartsAt)
            .Select(item => new TimetableSlotDto(
                item.Id, item.ClassId, item.Class.Name, item.Class.Section, item.TeacherId,
                item.Teacher.FullName, item.DayOfWeek, item.PeriodNumber, item.Subject,
                item.Room, item.StartsAt, item.EndsAt)).ToListAsync(ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<TimetableSlotDto>> Create(SaveTimetableSlotRequest request, CancellationToken ct)
    {
        var error = await Validate(request, null, ct);
        if (error is not null) return error;

        var slot = new TimetableSlot
        {
            SchoolId = Access.SchoolId(User), ClassId = request.ClassId, TeacherId = request.TeacherId,
            DayOfWeek = request.DayOfWeek, PeriodNumber = request.PeriodNumber,
            Subject = request.Subject.Trim(), Room = CleanRoom(request.Room),
            StartsAt = request.StartsAt, EndsAt = request.EndsAt
        };
        db.TimetableSlots.Add(slot);
        if (!await TrySave(ct)) return Conflict(new { message = "That period conflicts with another class, teacher, or room booking." });
        return Created($"/api/timetable/{slot.Id}", await Project(slot.Id, ct));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<TimetableSlotDto>> Update(int id, SaveTimetableSlotRequest request, CancellationToken ct)
    {
        var slot = await db.TimetableSlots.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (slot is null) return NotFound(new { message = "Timetable period not found." });
        var error = await Validate(request, id, ct);
        if (error is not null) return error;

        slot.ClassId = request.ClassId;
        slot.TeacherId = request.TeacherId;
        slot.DayOfWeek = request.DayOfWeek;
        slot.PeriodNumber = request.PeriodNumber;
        slot.Subject = request.Subject.Trim();
        slot.Room = CleanRoom(request.Room);
        slot.StartsAt = request.StartsAt;
        slot.EndsAt = request.EndsAt;
        if (!await TrySave(ct)) return Conflict(new { message = "That period conflicts with another class, teacher, or room booking." });
        return await Project(id, ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var slot = await db.TimetableSlots.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (slot is null) return NotFound(new { message = "Timetable period not found." });
        db.TimetableSlots.Remove(slot);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<ActionResult?> Validate(SaveTimetableSlotRequest request, int? currentId, CancellationToken ct)
    {
        if (request.PeriodNumber is < 1 or > 16 || !Enum.IsDefined(request.DayOfWeek) ||
            string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Length > 60 ||
            request.StartsAt >= request.EndsAt)
            return BadRequest(new { message = "Choose a weekday, period 1–16, subject, and valid start/end times." });

        if (!await db.Classes.AnyAsync(item => item.Id == request.ClassId, ct))
            return BadRequest(new { message = "Choose a class in this school." });
        var teacherAssigned = await db.SchoolMemberships.AnyAsync(item =>
            item.UserId == request.TeacherId && item.SchoolId == Access.SchoolId(User) && item.Role == UserRole.Teacher, ct);
        if (!teacherAssigned) return BadRequest(new { message = "Choose a teacher assigned to this school." });

        var room = CleanRoom(request.Room);
        var conflict = await db.TimetableSlots.AnyAsync(item => item.Id != currentId &&
            item.DayOfWeek == request.DayOfWeek &&
            (item.PeriodNumber == request.PeriodNumber ||
             item.StartsAt < request.EndsAt && request.StartsAt < item.EndsAt) &&
            (item.ClassId == request.ClassId || item.TeacherId == request.TeacherId ||
             (room != null && item.Room != null && item.Room.ToLower() == room.ToLower())), ct);
        if (conflict) return Conflict(new { message = "This period conflicts with an existing class, teacher, or room booking." });
        return null;
    }

    private async Task<bool> TrySave(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is
            Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 } or
            Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private Task<TimetableSlotDto> Project(int id, CancellationToken ct) =>
        db.TimetableSlots.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new TimetableSlotDto(item.Id, item.ClassId, item.Class.Name, item.Class.Section,
                item.TeacherId, item.Teacher.FullName, item.DayOfWeek, item.PeriodNumber,
                item.Subject, item.Room, item.StartsAt, item.EndsAt)).FirstAsync(ct);

    private static string? CleanRoom(string? room) => string.IsNullOrWhiteSpace(room) ? null : room.Trim();
}
