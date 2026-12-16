using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting("password-email")]
[Route("api/auth/password")]
public sealed class PasswordController(AppDbContext db, AccountEmail email, PasswordSecrets secrets) : ControllerBase
{
    public sealed record SendRequest(int SchoolId, string? Email, string? Role, string? Invite);
    public sealed record VerifyRequest(int SchoolId, Guid RequestId, string Code);
    public sealed record ResetRequest(int SchoolId, Guid RequestId, string Grant, string Password);

    [HttpPost("send")]
    public async Task<IActionResult> SendCode(SendRequest request, CancellationToken ct)
    {
        if (!email.Enabled) return StatusCode(503, new { message = "Email verification is temporarily unavailable." });

        var requestId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var memberships = db.SchoolMemberships.Include(item => item.User).Include(item => item.School)
            .Where(item => item.SchoolId == request.SchoolId && item.School.IsActive && !item.User.IsPlatformAdmin);
        SchoolMembership? membership;
        if (request.Invite is { Length: 64 })
        {
            var digest = secrets.Protect("invite", request.Invite);
            var userId = await db.PasswordChallenges
                .Where(item => item.InviteHash == digest && item.SchoolId == request.SchoolId && item.InviteExpiresAt > now)
                .Select(item => (int?)item.UserId).SingleOrDefaultAsync(ct);
            membership = await memberships.SingleOrDefaultAsync(item => item.UserId == userId && item.User.RequiresPasswordSetup, ct);
        }
        else if (request.Invite is null && request.Email is { Length: > 0 and <= 160 } &&
            Enum.TryParse<UserRole>(request.Role, out var role) && Enum.IsDefined(role))
        {
            var address = request.Email.Trim().ToLowerInvariant();
            membership = await memberships.SingleOrDefaultAsync(item => item.User.Email == address && item.Role == role, ct);
        }
        else membership = null;

        if (membership is null) return Accepted(new { requestId });

        var challenge = await db.PasswordChallenges.FindAsync([membership.UserId], ct);
        if (challenge?.LastSentAt > now.AddMinutes(-1)) return Accepted(new { requestId });

        if (challenge is null)
        {
            challenge = new PasswordChallenge { UserId = membership.UserId };
            db.PasswordChallenges.Add(challenge);
        }
        if (challenge.SchoolId != request.SchoolId)
        {
            challenge.InviteExpiresAt = null;
            challenge.InviteHash = null;
        }

        var code = PasswordSecrets.NewCode();
        challenge.SchoolId = request.SchoolId;
        challenge.RequestId = requestId;
        challenge.Version = Guid.NewGuid();
        challenge.SecretHash = secrets.Protect($"code/{requestId}", code);
        challenge.ExpiresAt = now.AddMinutes(10);
        challenge.LastSentAt = now;
        challenge.Attempts = 0;
        challenge.Verified = false;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Accepted(new { requestId }); }
        catch (DbUpdateException error) when (IsUniqueConflict(error)) { return Accepted(new { requestId }); }

        await email.Send(membership.User.Email, $"{membership.School.Name} verification code",
            $"Your SchoolPro verification code is {code}. It expires in 10 minutes.", ct);
        return Accepted(new { requestId });
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify(VerifyRequest request, CancellationToken ct)
    {
        var challenge = await FindActive(request.SchoolId, request.RequestId, ct);
        if (challenge is null || challenge.Verified || challenge.Attempts >= 5)
            return InvalidCode();

        challenge.Version = Guid.NewGuid();
        challenge.Attempts++;
        if (request.Code is not { Length: 6 } || !secrets.Verify($"code/{request.RequestId}", request.Code, challenge.SecretHash))
        {
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { }
            return InvalidCode();
        }

        var grant = PasswordSecrets.NewToken();
        challenge.SecretHash = secrets.Protect($"grant/{request.RequestId}", grant);
        challenge.Verified = true;
        challenge.ExpiresAt = DateTime.UtcNow.AddMinutes(5);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return InvalidCode(); }
        return Ok(new { grant });
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(ResetRequest request, CancellationToken ct)
    {
        if (request.Password.Length is < 12 or > 128)
            return BadRequest(new { message = "Choose a password between 12 and 128 characters." });

        var challenge = await FindActive(request.SchoolId, request.RequestId, ct);
        if (challenge is null || !challenge.Verified || request.Grant is not { Length: 64 } ||
            !secrets.Verify($"grant/{request.RequestId}", request.Grant, challenge.SecretHash))
            return InvalidCode();

        var user = await db.Users.SingleAsync(item => item.Id == challenge.UserId, ct);
        if (PasswordHasher.Verify(request.Password, user.PasswordHash))
            return BadRequest(new { message = "Choose a different password." });
        user.PasswordHash = PasswordHasher.Hash(request.Password);
        user.RequiresPasswordSetup = false;
        user.EmailVerifiedAt = DateTime.UtcNow;
        user.AuthVersion++;
        db.PasswordChallenges.Remove(challenge);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return InvalidCode(); }
        return NoContent();
    }

    private async Task<PasswordChallenge?> FindActive(int schoolId, Guid requestId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return await db.PasswordChallenges.SingleOrDefaultAsync(item => item.SchoolId == schoolId &&
            item.RequestId == requestId && item.ExpiresAt > now && db.SchoolMemberships.Any(membership =>
                membership.UserId == item.UserId && membership.SchoolId == schoolId &&
                membership.School.IsActive && !membership.User.IsPlatformAdmin), ct);
    }

    private BadRequestObjectResult InvalidCode() =>
        BadRequest(new { message = "The verification code or request is invalid or expired. Request a new code and try again." });

    private static bool IsUniqueConflict(DbUpdateException error) => error.InnerException is
        Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 1555 or 2067 } or
        Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation };
}
