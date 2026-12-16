using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Data;

public static partial class AcademicSetupSeeder
{
    public static void Seed(AppDbContext db)
    {
        var schools = db.Schools.IgnoreQueryFilters().AsNoTracking().ToList();
        foreach (var school in schools)
        {
            var campus = db.Campuses.IgnoreQueryFilters().FirstOrDefault(item => item.SchoolId == school.Id);
            if (campus is null)
            {
                campus = new Campus { SchoolId = school.Id, Name = "Main Campus", Code = "MAIN" };
                db.Campuses.Add(campus);
                db.SaveChanges();
            }

            var year = db.AcademicYears.IgnoreQueryFilters().FirstOrDefault(item => item.SchoolId == school.Id && item.IsCurrent)
                ?? db.AcademicYears.IgnoreQueryFilters().FirstOrDefault(item => item.SchoolId == school.Id);
            if (year is null)
            {
                var parts = YearNumbers().Matches(school.AcademicYear).Select(match => int.Parse(match.Value)).ToArray();
                var startYear = parts.FirstOrDefault(DateTime.Today.Year);
                year = new AcademicYear
                {
                    SchoolId = school.Id,
                    Name = school.AcademicYear,
                    StartsOn = new DateOnly(startYear, 6, 1),
                    EndsOn = new DateOnly(startYear + 1, 5, 31),
                    IsCurrent = true
                };
                db.AcademicYears.Add(year);
                db.SaveChanges();
            }
            else if (!year.IsCurrent)
            {
                year.IsCurrent = true;
                db.SaveChanges();
            }

            var classes = db.Classes.IgnoreQueryFilters().Where(item => item.SchoolId == school.Id).ToList();
            foreach (var classroom in classes)
            {
                classroom.CampusId ??= campus.Id;
                classroom.AcademicYearId ??= year.Id;
            }
            if (classes.Count > 0) db.SaveChanges();
        }
        db.ChangeTracker.Clear();
    }

    [GeneratedRegex("\\d{4}")]
    private static partial Regex YearNumbers();
}
