using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Data;

internal static class DemoTimetableSeeder
{
    private static readonly string[] Subjects = ["English", "Mathematics", "Science", "Social Studies", "Computer Science", "Hindi"];
    private static readonly string[] TeacherNames =
    [
        "Ananya Verma", "Vikram Rao", "Neha Kapoor", "Kavita Menon", "Arjun Shah", "Meera Joshi",
        "Sana Khan", "Rahul Iyer", "Nisha Das", "Aditya Singh", "Riya Patel", "Vivek Nair"
    ];

    public static void Seed(AppDbContext db, School school, IReadOnlyCollection<char> sections)
    {
        var sectionNames = sections.Select(section => section.ToString()).Order().ToArray();
        var gradeNames = Enumerable.Range(5, 6).Select(grade => $"Grade {grade}").ToArray();
        var classes = db.Classes.IgnoreQueryFilters()
            .Where(item => item.SchoolId == school.Id && sectionNames.Contains(item.Section) && gradeNames.Contains(item.Name))
            .OrderBy(item => item.Section).ThenBy(item => item.Id)
            .ToList();
        if (classes.Count != sectionNames.Length * gradeNames.Length) return;

        var emailSuffix = $"@{school.Slug}.local";
        var emails = TeacherNames.Select((_, index) => $"subject-teacher-{index + 1:00}{emailSuffix}").ToArray();
        var teacherIds = db.SchoolMemberships
            .Where(item => item.SchoolId == school.Id && item.Role == UserRole.Teacher && emails.Contains(item.User.Email))
            .OrderBy(item => item.User.Email)
            .Select(item => item.UserId)
            .ToList();
        if (teacherIds.Count > 0)
        {
            AssignDistinctAdvisers(db, school.Id, classes, teacherIds);
            return;
        }
        if (db.Users.Any(item => emails.Contains(item.Email))) return;

        var existing = db.TimetableSlots.IgnoreQueryFilters().Where(item => item.SchoolId == school.Id).ToList();
        var firstClass = classes.Single(item => item.Name == "Grade 5" && item.Section == sectionNames[0]);
        if (existing.Count > 0 && !IsOriginalSample(existing, firstClass)) return;

        using var transaction = db.Database.BeginTransaction();
        if (existing.Count > 0)
        {
            db.TimetableSlots.RemoveRange(existing);
            db.SaveChanges();
        }

        var teachers = TeacherNames.Select((name, index) => new User
        {
            FullName = name,
            Email = emails[index],
            PasswordHash = PasswordHasher.Hash("Showcase-Local-Teacher-2026!"),
            Role = UserRole.Teacher
        }).ToArray();
        db.SchoolMemberships.AddRange(teachers.Select(teacher => new SchoolMembership
        {
            SchoolId = school.Id, User = teacher, Role = UserRole.Teacher
        }));

        TimeOnly[] starts = [new(9, 0), new(9, 45), new(10, 45), new(11, 30), new(13, 0), new(13, 45)];
        var slots = new List<TimetableSlot>();
        foreach (var (section, sectionIndex) in sectionNames.Select((name, index) => (name, index)))
        {
            var sectionClasses = classes.Where(item => item.Section == section).ToLookup(item => item.Name);
            for (var gradeIndex = 0; gradeIndex < gradeNames.Length; gradeIndex++)
            {
                var classroom = sectionClasses[gradeNames[gradeIndex]].Single();
                for (var weekday = 1; weekday <= 5; weekday++)
                for (var period = 0; period < starts.Length; period++)
                {
                    // Each section group has one teacher per subject. Rotate subjects across the six grades.
                    var subject = (gradeIndex + weekday - 1 + period) % Subjects.Length;
                    slots.Add(new TimetableSlot
                    {
                        SchoolId = school.Id, ClassId = classroom.Id, Teacher = teachers[sectionIndex * Subjects.Length + subject],
                        DayOfWeek = (DayOfWeek)weekday, PeriodNumber = period + 1, Subject = Subjects[subject],
                        Room = $"Classroom {gradeIndex + 5}-{section}", StartsAt = starts[period], EndsAt = starts[period].AddMinutes(40)
                    });
                }
            }
        }

        db.TimetableSlots.AddRange(slots);
        db.SaveChanges();
        AssignDistinctAdvisers(db, school.Id, classes, teachers.Select(teacher => teacher.Id));
        transaction.Commit();
    }

    private static void AssignDistinctAdvisers(AppDbContext db, int schoolId, IReadOnlyCollection<SchoolClass> demoClasses, IEnumerable<int> subjectTeacherIds)
    {
        var demoIds = demoClasses.Select(item => item.Id).ToArray();
        var otherAdvisers = db.Classes.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && !demoIds.Contains(item.Id))
            .Select(item => item.TeacherId)
            .ToList();
        var used = otherAdvisers.ToHashSet();
        var duplicates = demoClasses.OrderBy(item => item.Id).Where(item => !used.Add(item.TeacherId)).ToArray();
        if (duplicates.Length == 0) return;
        var available = subjectTeacherIds.Where(id => !used.Contains(id)).ToHashSet();
        if (available.Count < duplicates.Length) return;
        var scheduled = db.TimetableSlots.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && demoIds.Contains(item.ClassId))
            .Select(item => new { item.ClassId, item.TeacherId }).Distinct().AsEnumerable()
            .ToLookup(item => item.ClassId, item => item.TeacherId);
        foreach (var classroom in duplicates)
        {
            var teacher = scheduled[classroom.Id].Order().FirstOrDefault(available.Contains);
            if (teacher == 0) teacher = available.Min();
            classroom.TeacherId = teacher;
            available.Remove(teacher);
        }
        db.SaveChanges();
    }

    private static bool IsOriginalSample(IReadOnlyCollection<TimetableSlot> slots, SchoolClass firstClass) =>
        slots.Count == 25 && slots.All(slot =>
            slot.ClassId == firstClass.Id && slot.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday &&
            slot.PeriodNumber is >= 1 and <= 5 && slot.Room == $"Classroom 5-{firstClass.Section}" &&
            slot.Subject == Subjects[(slot.PeriodNumber + (int)slot.DayOfWeek - 2) % 5] &&
            slot.StartsAt == new TimeOnly(9, 0).AddMinutes((slot.PeriodNumber - 1) * 35) &&
            slot.EndsAt == slot.StartsAt.AddMinutes(30));
}
