using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(item => item.Memberships).ThenInclude(item => item.School)
            .FirstOrDefaultAsync(item => item.Email == email, ct);
        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Invalid email or password." });

        if (user.IsPlatformAdmin)
        {
            if (request.Role != "PlatformAdmin" || request.SchoolId is not null)
                return Unauthorized(new { message = "Use the platform sign-in page for this account." });
            var token = tokens.Create(user);
            return new LoginResponse(token, user.Id, user.FullName, user.Email, "PlatformAdmin", true, null, null);
        }

        var membership = user.Memberships.FirstOrDefault(item =>
            item.SchoolId == request.SchoolId && item.School.IsActive);
        if (membership is null || (request.Role is not null && request.Role != membership.Role.ToString()))
            return Unauthorized(new { message = "Invalid credentials for the selected school and role." });

        if (user.RequiresPasswordSetup)
            return Conflict(new { code = "password_setup_required", message = "Verify your email and set a new password." });

        return new LoginResponse(
            tokens.Create(user, membership),
            user.Id,
            user.FullName,
            user.Email,
            membership.Role.ToString(),
            false,
            membership.SchoolId,
            ToBranding(membership.School));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken ct)
    {
        var id = Access.Id(User);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, ct);
        if (user is null) return Unauthorized(new { message = "Account not found." });

        SchoolBrandingDto? school = null;
        int? schoolId = null;
        if (!user.IsPlatformAdmin)
        {
            if (!int.TryParse(User.FindFirstValue("school_id"), out var activeSchoolId))
                return Unauthorized(new { message = "Your session has expired. Please sign in again." });

            schoolId = activeSchoolId;
            var entity = await db.Schools.AsNoTracking().FirstOrDefaultAsync(item => item.Id == schoolId, ct);
            if (entity is null || !entity.IsActive) return Unauthorized(new { message = "School access is no longer active." });
            school = ToBranding(entity);
        }

        return new CurrentUserDto(id, user.FullName, user.Email, Access.Role(User), user.IsPlatformAdmin, schoolId, school);
    }

    [HttpGet("school")]
    public async Task<ActionResult<SchoolBrandingDto>> School(string? hostname, string? slug, CancellationToken ct)
    {
        var schools = db.Schools.AsNoTracking().Where(school => school.IsActive);
        var school = string.IsNullOrWhiteSpace(hostname) ? null :
            await schools.SingleOrDefaultAsync(item => item.Hostname == hostname, ct);
        if (school is null && !string.IsNullOrWhiteSpace(slug))
            school = await schools.SingleOrDefaultAsync(item => item.Slug == slug, ct);

        return school is null
            ? NotFound(new { message = "Open the portal using the link provided by your school." })
            : ToBranding(school);
    }

    internal static SchoolBrandingDto ToBranding(School school) => new(
        school.Id, school.Name, school.Slug, school.LogoUrl,
        school.PrimaryColor, school.AccentColor, school.AcademicYear, school.Locale, school.PhotoUrl, school.Hostname);
}
