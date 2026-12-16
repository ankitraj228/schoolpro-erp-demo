using SchoolPro.Api.Models;

namespace SchoolPro.Api.Contracts;

public record LoginRequest(string Email, string Password, int? SchoolId = null, string? Role = null);

public record LoginResponse(
    string Token,
    int Id,
    string FullName,
    string Email,
    string Role,
    bool IsPlatformAdmin,
    int? SchoolId,
    SchoolBrandingDto? School);

public record UserDto(int Id, string FullName, string Email, string Role, IReadOnlyList<string>? Subjects = null);

public record CurrentUserDto(
    int Id,
    string FullName,
    string Email,
    string Role,
    bool IsPlatformAdmin,
    int? SchoolId,
    SchoolBrandingDto? School);

public record SchoolBrandingDto(
    int Id,
    string Name,
    string Slug,
    string? LogoUrl,
    string PrimaryColor,
    string AccentColor,
    string AcademicYear,
    string Locale,
    string? PhotoUrl = null,
    string? Hostname = null);

public record CreateSchoolRequest(
    string Name,
    string Slug,
    string AdminFullName,
    string AdminEmail,
    string AdminPassword,
    string? LogoUrl,
    string? PrimaryColor,
    string? AccentColor,
    string? AcademicYear,
    string? Locale,
    string? PhotoUrl = null,
    string? Hostname = null);

public record UpdateBrandingRequest(
    string Name,
    string? LogoUrl,
    string PrimaryColor,
    string AccentColor,
    string AcademicYear,
    string Locale);

public record CreateUserRequest(string FullName, string Email, UserRole Role);

public record UpdateTeacherRequest(string FullName, string Email);

public record AssignClassTeacherRequest(int TeacherId);

public record ClassDto(int Id, string Name, string Section, int TeacherId, string TeacherName, int StudentCount, int? CampusId = null, int? AcademicYearId = null);

public record CampusDto(int Id, string Name, string Code, bool IsActive);

public record CreateCampusRequest(string Name, string Code);

public record AcademicYearDto(int Id, string Name, DateOnly StartsOn, DateOnly EndsOn, bool IsCurrent);

public record CreateAcademicYearRequest(string Name, DateOnly StartsOn, DateOnly EndsOn, bool IsCurrent);

public record TimetableSlotDto(
    int Id, int ClassId, string ClassName, string Section, int TeacherId, string TeacherName,
    DayOfWeek DayOfWeek, int PeriodNumber, string Subject, string? Room, TimeOnly StartsAt, TimeOnly EndsAt);

public record SaveTimetableSlotRequest(
    int ClassId, int TeacherId, DayOfWeek DayOfWeek, int PeriodNumber,
    string Subject, string? Room, TimeOnly StartsAt, TimeOnly EndsAt);

public record UpsertClassRequest(string Name, string Section, int TeacherId, int? CampusId = null, int? AcademicYearId = null);

public record StudentDto(
    int Id,
    string FullName,
    string RollNumber,
    int ClassId,
    string ClassName,
    int ParentId,
    string ParentName);

public record CreateStudentRequest(string FullName, string RollNumber, int ClassId, int? ParentId = null,
    DateOnly? DateOfBirth = null, string? MedicalNotes = null, string? ParentName = null, string? ParentEmail = null);

public record UpsertStudentRequest(string FullName, string RollNumber, int ClassId, int ParentId, DateOnly? DateOfBirth = null, string? MedicalNotes = null);

public record AttendanceDto(int StudentId, string FullName, DateOnly Date, string Status, int PeriodNumber);

public record RosterRowDto(int StudentId, string FullName, string RollNumber, string? Status, int PeriodNumber);

public record AttendanceItem(int StudentId, AttendanceStatus Status);

public record SaveAttendanceRequest(DateOnly Date, int ClassId, List<AttendanceItem> Records, int PeriodNumber = 0);

public record AssessmentDto(
    int Id, int ClassId, string ClassName, string Section, string Name, string Subject,
    string Term, DateOnly Date, decimal MaximumScore, AssessmentStatus Status, int ResultCount);

public record CreateAssessmentRequest(
    int ClassId, string Name, string Subject, string Term, DateOnly Date, decimal MaximumScore);

public record AssessmentResultItem(int StudentId, decimal Score, string? Remarks);

public record SaveAssessmentResultsRequest(IReadOnlyList<AssessmentResultItem> Results);

public record AssessmentResultDto(int StudentId, string StudentName, string RollNumber, bool IsRecorded, decimal Score, string? Remarks);

public record ReportCardItemDto(
    int AssessmentId, string AssessmentName, string Subject, string Term, DateOnly Date,
    decimal Score, decimal MaximumScore, decimal Percentage, string? Remarks);

public record StudentReportCardDto(
    StudentDto Student, string Term, IReadOnlyList<ReportCardItemDto> Results, decimal AveragePercentage);

public record FeeDto(
    int Id,
    int StudentId,
    string StudentName,
    string Description,
    decimal Amount,
    DateOnly DueDate,
    string Status);

public record CreateFeeRequest(int StudentId, string Description, decimal Amount, DateOnly DueDate);

public record UpdateFeeRequest(string Description, decimal Amount, DateOnly DueDate);

public record GradeDto(int Id, int StudentId, string StudentName, string Subject, string Term, decimal Score);

public record CreateGradeRequest(int StudentId, string Subject, string Term, decimal Score);

public record StudentDetailDto(
    StudentDto Student,
    IReadOnlyList<AttendanceDto> Attendance,
    IReadOnlyList<FeeDto> Fees,
    IReadOnlyList<GradeDto> Grades,
    DateOnly? DateOfBirth = null,
    string? MedicalNotes = null,
    IReadOnlyList<StudentDto>? Siblings = null);

public record DashboardDto(
    int Students,
    int Classes,
    int PendingFees,
    int AbsentToday,
    IReadOnlyList<StudentDto> Children);

public record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
