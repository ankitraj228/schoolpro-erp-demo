using SchoolPro.Api.Auth;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any())
        {
            if (!db.Users.Any(user => user.Email == "platform@schoolpro.local"))
            {
                db.Users.Add(PlatformAdmin());
            }
            db.SaveChanges();
            return;
        }

        var admin = User("Priya Sharma", "admin@schoolpro.local", "Showcase-Local-Admin-2026!", UserRole.Admin);
        var teacher = User("Rohan Mehta", "teacher@schoolpro.local", "Showcase-Local-Teacher-2026!", UserRole.Teacher);
        var parent = User("Anita Das", "parent@schoolpro.local", "Showcase-Local-Parent-2026!", UserRole.Parent);
        db.Users.AddRange(admin, teacher, parent, PlatformAdmin());
        db.SaveChanges();

        db.SchoolMemberships.AddRange(
            new SchoolMembership { UserId = admin.Id, SchoolId = 1, Role = UserRole.Admin },
            new SchoolMembership { UserId = teacher.Id, SchoolId = 1, Role = UserRole.Teacher },
            new SchoolMembership { UserId = parent.Id, SchoolId = 1, Role = UserRole.Parent });
        db.SaveChanges();

        var grade5 = new SchoolClass { SchoolId = 1, Name = "Grade 5", Section = "A", TeacherId = teacher.Id };
        db.Classes.Add(grade5);
        db.SaveChanges();

        var aarav = Student("Aarav Das", "5A01", grade5.Id, parent.Id);
        var meera = Student("Meera Das", "5A02", grade5.Id, parent.Id);
        var kabir = Student("Kabir Das", "5A03", grade5.Id, parent.Id);
        db.Students.AddRange(aarav, meera, kabir);
        db.SaveChanges();

        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        db.Attendance.AddRange(
            Mark(aarav.Id, yesterday, AttendanceStatus.Present, teacher.Id),
            Mark(meera.Id, yesterday, AttendanceStatus.Absent, teacher.Id),
            Mark(kabir.Id, yesterday, AttendanceStatus.Late, teacher.Id));

        db.Fees.AddRange(
            new FeeRecord
            {
                SchoolId = 1,
                StudentId = aarav.Id,
                Description = "Term 1 tuition",
                Amount = 2500,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)),
                Status = FeeStatus.Pending
            },
            new FeeRecord
            {
                SchoolId = 1,
                StudentId = meera.Id,
                Description = "Term 1 tuition",
                Amount = 2500,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
                Status = FeeStatus.Paid
            });

        db.Grades.AddRange(
            new Grade { SchoolId = 1, StudentId = aarav.Id, Subject = "Math", Term = "Term 1", Score = 88, RecordedById = teacher.Id },
            new Grade { SchoolId = 1, StudentId = meera.Id, Subject = "Science", Term = "Term 1", Score = 91, RecordedById = teacher.Id },
            new Grade { SchoolId = 1, StudentId = kabir.Id, Subject = "English", Term = "Term 1", Score = 76, RecordedById = teacher.Id });

        db.SaveChanges();
    }

    private static User User(string name, string email, string password, UserRole role) => new()
    {
        FullName = name,
        Email = email,
        PasswordHash = PasswordHasher.Hash(password),
        Role = role
    };

    private static User PlatformAdmin() => new()
    {
        FullName = "SchoolPro Support",
        Email = "platform@schoolpro.local",
        PasswordHash = PasswordHasher.Hash("Showcase-Local-Platform-2026!"),
        Role = UserRole.Admin,
        IsPlatformAdmin = true
    };

    private static Student Student(string name, string roll, int classId, int parentId) => new()
    {
        SchoolId = 1,
        FullName = name,
        RollNumber = roll,
        ClassId = classId,
        ParentId = parentId
    };

    private static Attendance Mark(int studentId, DateOnly date, AttendanceStatus status, int teacherId) => new()
    {
        SchoolId = 1,
        StudentId = studentId,
        Date = date,
        Status = status,
        MarkedById = teacherId
    };
}
