namespace SchoolPro.Api.Models;

public enum UserRole
{
    Admin,
    Teacher,
    Parent
}

public enum AttendanceStatus
{
    Present,
    Absent,
    Late
}

public enum FeeStatus
{
    Pending,
    Paid
}

public enum AssessmentStatus
{
    Draft,
    Published
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool RequiresPasswordSetup { get; set; }
    public DateTime? EmailVerifiedAt { get; set; }
    public int AuthVersion { get; set; }
    public UserRole Role { get; set; }
    public bool IsPlatformAdmin { get; set; }
    public ICollection<SchoolMembership> Memberships { get; set; } = [];
    public ICollection<SchoolClass> Classes { get; set; } = [];
    public ICollection<Student> Children { get; set; } = [];
}

public interface ISchoolOwned
{
    int SchoolId { get; set; }
}

public class School
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? LogoUrl { get; set; }
    public string? PhotoUrl { get; set; }
    public string? Hostname { get; set; }
    public string PrimaryColor { get; set; } = "#1d4ed8";
    public string AccentColor { get; set; } = "#ffffff";
    public string AcademicYear { get; set; } = "2026–2027";
    public string Locale { get; set; } = "en-IN";
    public bool IsActive { get; set; } = true;
    public ICollection<SchoolMembership> Memberships { get; set; } = [];
    public ICollection<Campus> Campuses { get; set; } = [];
    public ICollection<AcademicYear> AcademicYears { get; set; } = [];
}

public class Campus : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public ICollection<SchoolClass> Classes { get; set; } = [];
}

public class AcademicYear : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public string Name { get; set; } = "";
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public bool IsCurrent { get; set; }
    public ICollection<SchoolClass> Classes { get; set; } = [];
}

public class SchoolMembership
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public UserRole Role { get; set; }
}

public class SchoolClass : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Section { get; set; } = "";
    public int TeacherId { get; set; }
    public User Teacher { get; set; } = null!;
    public int? CampusId { get; set; }
    public Campus? Campus { get; set; }
    public int? AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    public ICollection<Student> Students { get; set; } = [];
    public ICollection<TimetableSlot> TimetableSlots { get; set; } = [];
    public ICollection<Assessment> Assessments { get; set; } = [];
}

public class Student : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public string FullName { get; set; } = "";
    public string RollNumber { get; set; } = "";
    public int ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public int ParentId { get; set; }
    public User Parent { get; set; } = null!;
    public DateOnly? DateOfBirth { get; set; }
    public string? MedicalNotes { get; set; }
    public ICollection<Attendance> AttendanceRecords { get; set; } = [];
    public ICollection<FeeRecord> Fees { get; set; } = [];
    public ICollection<Grade> Grades { get; set; } = [];
}

public class Attendance : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public int MarkedById { get; set; }
    public int PeriodNumber { get; set; }
}

public class TimetableSlot : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public int TeacherId { get; set; }
    public User Teacher { get; set; } = null!;
    public DayOfWeek DayOfWeek { get; set; }
    public int PeriodNumber { get; set; }
    public string Subject { get; set; } = "";
    public string? Room { get; set; }
    public TimeOnly StartsAt { get; set; }
    public TimeOnly EndsAt { get; set; }
}

public class Assessment : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Term { get; set; } = "";
    public DateOnly Date { get; set; }
    public decimal MaximumScore { get; set; }
    public AssessmentStatus Status { get; set; } = AssessmentStatus.Draft;
    public ICollection<AssessmentResult> Results { get; set; } = [];
}

public class AssessmentResult : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public decimal Score { get; set; }
    public string? Remarks { get; set; }
    public int RecordedById { get; set; }
}

public class FeeRecord : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public FeeStatus Status { get; set; }
}

public class Grade : ISchoolOwned
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public string Subject { get; set; } = "";
    public string Term { get; set; } = "";
    public decimal Score { get; set; }
    public int RecordedById { get; set; }
}
