using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[ApiController]
[Route("api/schools")]
public class SchoolsController(AppDbContext db) : ControllerBase
{
    [Authorize]
    [HttpGet("current")]
    public async Task<ActionResult<SchoolBrandingDto>> Current(CancellationToken ct)
    {
        if (Access.IsPlatformAdmin(User)) return BadRequest(new { message = "Platform accounts do not have a current school." });
        var school = await db.Schools.AsNoTracking().FirstOrDefaultAsync(item => item.Id == Access.SchoolId(User), ct);
        return school is null ? NotFound(new { message = "School not found." }) : AuthController.ToBranding(school);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("current/branding")]
    public async Task<ActionResult<SchoolBrandingDto>> UpdateBranding(UpdateBrandingRequest request, CancellationToken ct)
    {
        var school = await db.Schools.FirstOrDefaultAsync(item => item.Id == Access.SchoolId(User), ct);
        if (school is null) return NotFound(new { message = "School not found." });

        var error = ValidateBranding(request.Name, request.LogoUrl, request.PrimaryColor, request.AccentColor, request.AcademicYear, request.Locale);
        if (error is not null) return BadRequest(new { message = error });

        school.Name = request.Name.Trim();
        school.LogoUrl = NormalizeLogo(request.LogoUrl);
        school.PrimaryColor = request.PrimaryColor;
        school.AccentColor = request.AccentColor;
        school.AcademicYear = request.AcademicYear.Trim();
        school.Locale = request.Locale.Trim();
        await db.SaveChangesAsync(ct);
        return AuthController.ToBranding(school);
    }

    private static string? ValidateBranding(string name, string? logo, string primary, string accent, string year, string locale)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120) return "School name must be between 1 and 120 characters.";
        if (logo is { Length: > 500 } || !IsSafeLogo(logo)) return "Logo must be an HTTPS URL or a local path.";
        if (!Regex.IsMatch(primary, "^#[0-9a-fA-F]{6}$") || !Regex.IsMatch(accent, "^#[0-9a-fA-F]{6}$"))
            return "Choose valid six-digit hex colors for the school palette.";
        if (string.IsNullOrWhiteSpace(year) || year.Trim().Length > 20) return "Academic year is required.";
        if (string.IsNullOrWhiteSpace(locale) || locale.Trim().Length > 12) return "Choose a valid locale.";
        return null;
    }

    internal static bool IsSafeLogo(string? logo)
    {
        if (string.IsNullOrWhiteSpace(logo)) return true;
        if (logo.StartsWith('/') && !logo.StartsWith("//")) return true;
        return Uri.TryCreate(logo, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    }

    private static string? NormalizeLogo(string? logo) => string.IsNullOrWhiteSpace(logo) ? null : logo.Trim();
}

[Authorize(Roles = "PlatformAdmin")]
[ApiController]
[Route("api/platform/schools")]
public class PlatformSchoolsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<SchoolBrandingDto>>> List(CancellationToken ct) =>
        await db.Schools.AsNoTracking().OrderBy(school => school.Name)
            .Select(school => new SchoolBrandingDto(
                school.Id, school.Name, school.Slug, school.LogoUrl,
                school.PrimaryColor, school.AccentColor, school.AcademicYear, school.Locale, school.PhotoUrl, school.Hostname))
            .ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<SchoolBrandingDto>> Create(CreateSchoolRequest request, CancellationToken ct)
    {
        var slug = request.Slug.Trim().ToLowerInvariant();
        var email = request.AdminEmail.Trim().ToLowerInvariant();
        var hostname = string.IsNullOrWhiteSpace(request.Hostname) ? null : request.Hostname.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
            return BadRequest(new { message = "Enter a school name up to 120 characters." });
        if (!Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || slug.Length > 80)
            return BadRequest(new { message = "Use a short school URL slug with lowercase letters, numbers, and hyphens." });
        if (!email.Contains('@') || string.IsNullOrWhiteSpace(request.AdminFullName) || request.AdminPassword.Length < 8)
            return BadRequest(new { message = "Provide a school admin name, valid email, and password of at least 8 characters." });
        if (string.IsNullOrWhiteSpace(request.LogoUrl) || request.LogoUrl.Length > 500 || !SchoolsController.IsSafeLogo(request.LogoUrl) ||
            string.IsNullOrWhiteSpace(request.PhotoUrl) || request.PhotoUrl.Length > 500 || !SchoolsController.IsSafeLogo(request.PhotoUrl))
            return BadRequest(new { message = "Provide both a logo and a campus photo using HTTPS URLs or local paths." });
        if (hostname is not null && (hostname.Length > 253 || !hostname.Contains('.') ||
            hostname.EndsWith('.') || Uri.CheckHostName(hostname) != UriHostNameType.Dns))
            return BadRequest(new { message = "Provide a DNS hostname without a scheme, port, or path." });
        if (hostname is not null && await db.Schools.AnyAsync(school => school.Hostname == hostname, ct))
            return Conflict(new { message = "That hostname is already assigned to a school." });
        var primary = string.IsNullOrWhiteSpace(request.PrimaryColor) ? "#1d4ed8" : request.PrimaryColor;
        var accent = string.IsNullOrWhiteSpace(request.AccentColor) ? "#ffffff" : request.AccentColor;
        if (!Regex.IsMatch(primary, "^#[0-9a-fA-F]{6}$") || !Regex.IsMatch(accent, "^#[0-9a-fA-F]{6}$"))
            return BadRequest(new { message = "Choose valid six-digit hex colors for the school palette." });
        if (await db.Schools.AnyAsync(school => school.Slug == slug, ct))
            return Conflict(new { message = "That school URL slug is already in use." });
        if (await db.Users.AnyAsync(user => user.Email == email, ct))
            return Conflict(new { message = "That admin email is already registered." });

        var school = new School
        {
            Name = request.Name.Trim(),
            Slug = slug,
            LogoUrl = request.LogoUrl.Trim(),
            PhotoUrl = request.PhotoUrl.Trim(),
            Hostname = hostname,
            PrimaryColor = primary,
            AccentColor = accent,
            AcademicYear = string.IsNullOrWhiteSpace(request.AcademicYear) ? "2026–2027" : request.AcademicYear.Trim(),
            Locale = string.IsNullOrWhiteSpace(request.Locale) ? "en-IN" : request.Locale.Trim()
        };
        var admin = new User
        {
            FullName = request.AdminFullName.Trim(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.AdminPassword),
            RequiresPasswordSetup = true,
            Role = UserRole.Admin
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Schools.Add(school);
        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);
        db.SchoolMemberships.Add(new SchoolMembership { SchoolId = school.Id, UserId = admin.Id, Role = UserRole.Admin });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Created($"/api/platform/schools/{school.Id}", AuthController.ToBranding(school));
    }
}
