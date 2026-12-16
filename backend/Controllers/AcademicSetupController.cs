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
[Route("api/academics")]
public class AcademicSetupController(AppDbContext db) : ControllerBase
{
    [HttpGet("campuses")]
    public async Task<ActionResult<List<CampusDto>>> ListCampuses(CancellationToken ct) =>
        await db.Campuses.AsNoTracking().OrderBy(item => item.Name)
            .Select(item => new CampusDto(item.Id, item.Name, item.Code, item.IsActive)).ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("campuses")]
    public async Task<ActionResult<CampusDto>> CreateCampus(CreateCampusRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var code = request.Code.Trim().ToUpperInvariant();
        if (name.Length is < 2 or > 100 || code.Length is < 2 or > 24)
            return BadRequest(new { message = "Campus name must be 2–100 characters and code must be 2–24 characters." });
        if (await db.Campuses.AnyAsync(item => item.Code == code, ct))
            return Conflict(new { message = "That campus code is already in use." });

        var campus = new Campus { Name = name, Code = code, SchoolId = Access.SchoolId(User) };
        db.Campuses.Add(campus);
        await db.SaveChangesAsync(ct);
        return Created($"/api/academics/campuses/{campus.Id}", new CampusDto(campus.Id, campus.Name, campus.Code, campus.IsActive));
    }

    [HttpGet("years")]
    public async Task<ActionResult<List<AcademicYearDto>>> ListYears(CancellationToken ct) =>
        await db.AcademicYears.AsNoTracking().OrderByDescending(item => item.StartsOn)
            .Select(item => new AcademicYearDto(item.Id, item.Name, item.StartsOn, item.EndsOn, item.IsCurrent)).ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("years")]
    public async Task<ActionResult<AcademicYearDto>> CreateYear(CreateAcademicYearRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (name.Length is < 4 or > 24 || request.StartsOn >= request.EndsOn)
            return BadRequest(new { message = "Provide a year name and a valid start and end date." });
        if (await db.AcademicYears.AnyAsync(item => item.Name == name, ct))
            return Conflict(new { message = "That academic year already exists." });

        var year = new AcademicYear
        {
            SchoolId = Access.SchoolId(User), Name = name,
            StartsOn = request.StartsOn, EndsOn = request.EndsOn
        };
        db.AcademicYears.Add(year);
        await db.SaveChangesAsync(ct);
        if (request.IsCurrent) await SetCurrent(year, ct);
        return Created($"/api/academics/years/{year.Id}", new AcademicYearDto(year.Id, year.Name, year.StartsOn, year.EndsOn, year.IsCurrent));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("years/{id:int}/current")]
    public async Task<ActionResult<AcademicYearDto>> SetCurrentYear(int id, CancellationToken ct)
    {
        var year = await db.AcademicYears.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (year is null) return NotFound(new { message = "Academic year not found." });
        await SetCurrent(year, ct);
        return new AcademicYearDto(year.Id, year.Name, year.StartsOn, year.EndsOn, year.IsCurrent);
    }

    private async Task SetCurrent(AcademicYear selected, CancellationToken ct)
    {
        var years = await db.AcademicYears.Where(item => item.SchoolId == selected.SchoolId).ToListAsync(ct);
        foreach (var year in years) year.IsCurrent = false;
        await db.SaveChangesAsync(ct);
        selected.IsCurrent = true;
        await db.SaveChangesAsync(ct);
    }
}
