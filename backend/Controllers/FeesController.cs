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
[Route("api/fees")]
public class FeesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<FeeDto>>> List(int? studentId, CancellationToken ct)
    {
        var visible = Access.Students(db, User).Select(student => student.Id);
        var query = db.Fees.AsNoTracking().Where(fee => visible.Contains(fee.StudentId));
        if (studentId is > 0)
        {
            query = query.Where(fee => fee.StudentId == studentId);
        }

        return await query
            .OrderByDescending(fee => fee.DueDate)
            .Take(50)
            .Select(fee => new FeeDto(
                fee.Id,
                fee.StudentId,
                fee.Student.FullName,
                fee.Description,
                fee.Amount,
                fee.DueDate,
                fee.Status.ToString()))
            .ToListAsync(ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<FeeDto>> Create(CreateFeeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Description) || request.Amount <= 0)
        {
            return BadRequest(new { message = "Description and a positive amount are required." });
        }

        var student = await db.Students.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.StudentId, ct);
        if (student is null)
        {
            return BadRequest(new { message = "Pick a student." });
        }

        var fee = new FeeRecord
        {
            StudentId = request.StudentId,
            Description = request.Description.Trim(),
            Amount = request.Amount,
            DueDate = request.DueDate,
            Status = FeeStatus.Pending
        };
        db.Fees.Add(fee);
        await db.SaveChangesAsync(ct);
        return Created($"/api/fees/{fee.Id}", new FeeDto(fee.Id, fee.StudentId, student.FullName, fee.Description, fee.Amount, fee.DueDate, fee.Status.ToString()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<FeeDto>> Update(int id, UpdateFeeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Description) || request.Amount <= 0)
            return BadRequest(new { message = "Description and a positive amount are required." });

        var fee = await db.Fees.Include(item => item.Student)
            .FirstOrDefaultAsync(item => item.Id == id, ct);
        if (fee is null) return NotFound(new { message = "Fee record not found." });

        fee.Description = request.Description.Trim();
        fee.Amount = request.Amount;
        fee.DueDate = request.DueDate;
        await db.SaveChangesAsync(ct);
        return new FeeDto(fee.Id, fee.StudentId, fee.Student.FullName, fee.Description, fee.Amount, fee.DueDate, fee.Status.ToString());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> Pay(int id, CancellationToken ct)
    {
        var fee = await db.Fees.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (fee is null)
        {
            return NotFound(new { message = "Fee record not found." });
        }

        fee.Status = FeeStatus.Paid;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
