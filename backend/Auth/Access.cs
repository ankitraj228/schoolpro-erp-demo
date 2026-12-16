using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Auth;

public static class Access
{
    public static int Id(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static string Role(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Role) ?? "";

    public static int SchoolId(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue("school_id")!);

    public static bool IsPlatformAdmin(ClaimsPrincipal user) =>
        user.FindFirstValue("platform_admin") == "true";

    public static IQueryable<Student> Students(AppDbContext db, ClaimsPrincipal user)
    {
        var query = db.Students.AsNoTracking();
        var id = Id(user);
        return Role(user) switch
        {
            "Admin" => query,
            "Teacher" => query.Where(student => student.Class.TeacherId == id),
            "Parent" => query.Where(student => student.ParentId == id),
            _ => query.Where(_ => false)
        };
    }
}

public static class Paging
{
    public const int MaxPageSize = 25;

    public static (int Page, int Size) Normalize(int? page, int? pageSize)
    {
        var current = page is > 0 ? page.Value : 1;
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, MaxPageSize) : 20;
        return (current, size);
    }
}
