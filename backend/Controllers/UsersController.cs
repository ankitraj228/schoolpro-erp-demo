using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/users")]
public class UsersController(AppDbContext db, AccountEmail mail, PasswordSecrets secrets) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<UserDto>>> List(string? role, string? q, int? page, int? pageSize, CancellationToken ct)
    {
        var (current, size) = Paging.Normalize(page, pageSize);
        var schoolId = Access.SchoolId(User);
        var query = db.SchoolMemberships.AsNoTracking()
            .Where(membership => membership.SchoolId == schoolId);

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<UserRole>(role, true, out var parsed))
        {
            query = query.Where(membership => membership.Role == parsed);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(membership => membership.User.FullName.ToLower().Contains(term) || membership.User.Email.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(membership => membership.User.FullName)
            .ThenBy(membership => membership.UserId)
            .Skip((current - 1) * size)
            .Take(size)
            .Select(membership => new UserDto(membership.UserId, membership.User.FullName, membership.User.Email, membership.Role.ToString(), null))
            .ToListAsync(ct);

        var teacherIds = items.Where(item => item.Role == nameof(UserRole.Teacher)).Select(item => item.Id).ToArray();
        if (teacherIds.Length > 0)
        {
            var assignments = await db.TimetableSlots.AsNoTracking()
                .Where(slot => slot.SchoolId == schoolId && teacherIds.Contains(slot.TeacherId))
                .Select(slot => new { slot.TeacherId, slot.Subject })
                .Distinct()
                .ToListAsync(ct);
            var subjectsByTeacher = assignments.ToLookup(item => item.TeacherId, item => item.Subject);
            items = items.Select(item => item.Role == nameof(UserRole.Teacher)
                ? item with { Subjects = subjectsByTeacher[item.Id].Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray() }
                : item).ToList();
        }

        return new PageResult<UserDto>(items, total, current, size);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var name = request.FullName.Trim();
        if (name.Length is < 1 or > 120 || email.Length > 160 ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
            return BadRequest(new { message = "Enter a name and a valid email address." });

        if (!Enum.IsDefined(request.Role) || request.Role == UserRole.Admin)
        {
            return BadRequest(new { message = "Create a Teacher or Parent account." });
        }

        if (await db.Users.AnyAsync(user => user.Email == email, ct))
        {
            return Conflict(new { message = "That email is already registered." });
        }

        var school = await db.Schools.SingleAsync(item => item.Id == Access.SchoolId(User), ct);
        var invite = PasswordSecrets.NewToken();
        var link = mail.SetupLink(school, invite);
        if (!mail.Enabled || link is null)
            return StatusCode(503, new { message = "School email invitations are not configured. Contact SchoolPro support." });

        var user = new User
        {
            FullName = name,
            Email = email,
            RequiresPasswordSetup = true,
            Role = request.Role
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            db.SchoolMemberships.Add(new SchoolMembership { User = user, SchoolId = school.Id, Role = request.Role });
            await db.SaveChangesAsync(ct);
            db.PasswordChallenges.Add(secrets.CreateInvitation(user.Id, school.Id, invite));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        var invitationSent = await mail.SendInvitation(school, user.Email, request.Role, link, ct);
        return Created($"/api/users/{user.Id}", new { user.Id, user.FullName, user.Email, role = request.Role.ToString(), invitationSent });
    }

    [HttpPost("{id:int}/invite")]
    public async Task<IActionResult> ResendInvitation(int id, CancellationToken ct)
    {
        var schoolId = Access.SchoolId(User);
        var membership = await db.SchoolMemberships.Include(item => item.User).Include(item => item.School)
            .SingleOrDefaultAsync(item => item.SchoolId == schoolId && item.UserId == id &&
                item.Role != UserRole.Admin && item.User.RequiresPasswordSetup, ct);
        if (membership is null) return NotFound(new { message = "Pending invitation not found." });

        var invite = PasswordSecrets.NewToken();
        var link = mail.SetupLink(membership.School, invite);
        if (!mail.Enabled || link is null) return StatusCode(503, new { message = "School email invitations are not configured." });

        var challenge = await db.PasswordChallenges.FindAsync([id], ct);
        if (challenge is null)
        {
            challenge = new PasswordChallenge { UserId = id, SchoolId = schoolId, RequestId = Guid.NewGuid() };
            db.PasswordChallenges.Add(challenge);
        }
        if (challenge.SchoolId != schoolId) return Conflict(new { message = "An email verification request exists for another school." });
        var now = DateTime.UtcNow;
        if (challenge.InviteExpiresAt > now.AddHours(24).AddMinutes(-1))
            return StatusCode(429, new { message = "Please wait a minute before resending the invitation." });
        challenge.InviteHash = secrets.Protect("invite", invite);
        challenge.InviteExpiresAt = now.AddHours(24);
        challenge.Version = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Another request updated the invitation. Try again." }); }

        return await mail.SendInvitation(membership.School, membership.User.Email, membership.Role, link, ct)
            ? NoContent()
            : StatusCode(503, new { message = "The invitation could not be delivered. Try again in a minute." });
    }

    [HttpPut("teachers/{id:int}")]
    public async Task<ActionResult<UserDto>> UpdateTeacher(int id, UpdateTeacherRequest request, CancellationToken ct)
    {
        var schoolId = Access.SchoolId(User);
        var user = await db.SchoolMemberships
            .Where(item => item.SchoolId == schoolId && item.UserId == id && item.Role == UserRole.Teacher && !item.User.IsPlatformAdmin)
            .Select(item => item.User).SingleOrDefaultAsync(ct);
        if (user is null) return NotFound(new { message = "Teacher not found in this school." });

        var name = request.FullName.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        if (name.Length is < 1 or > 120 || email.Length > 160 ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
            return BadRequest(new { message = "Enter a name up to 120 characters and a valid email address." });

        if (await db.SchoolMemberships.AnyAsync(item => item.UserId == id && item.SchoolId != schoolId, ct))
            return Conflict(new { message = "This teacher has a shared account. Contact platform support to change their profile." });
        if (await db.Users.AnyAsync(item => item.Id != id && item.Email == email, ct))
            return Conflict(new { message = "That email is already registered." });

        user.FullName = name;
        if (user.Email != email)
        {
            user.Email = email;
            user.EmailVerifiedAt = null;
            user.AuthVersion++;
            var challenge = await db.PasswordChallenges.FindAsync([id], ct);
            if (challenge is not null) db.PasswordChallenges.Remove(challenge);
        }
        await db.SaveChangesAsync(ct);
        return new UserDto(user.Id, user.FullName, user.Email, UserRole.Teacher.ToString());
    }
}
