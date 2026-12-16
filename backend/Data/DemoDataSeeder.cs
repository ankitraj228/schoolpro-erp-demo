using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Data;

public static class DemoDataSeeder
{
    private const int StudentsPerSection = 30;
    private const int AttendanceDays = 20;
    private const string ParentPassword = "Showcase-Local-Parent-2026!";
    private static readonly int[] Grades = [5, 6, 7, 8, 9, 10];
    private static readonly char[] SchoolXSections = ['A', 'B'];
    private static readonly char[] SchoolYSections = ['C', 'D'];
    private static readonly string[] FirstNames =
    [
        "Aarav", "Aanya", "Advait", "Anaya", "Arjun", "Diya", "Ishaan", "Isha", "Kabir", "Kiara",
        "Krish", "Meera", "Neel", "Nisha", "Reyansh", "Riya", "Vihaan", "Zara", "Dev", "Mira",
        "Rohan", "Saanvi", "Vivaan", "Tara", "Aditya", "Myra", "Dhruv", "Anika", "Yash", "Sara"
    ];
    private static readonly string[] LastNames =
    [
        "Sharma", "Patel", "Das", "Mehta", "Rao", "Kapoor", "Nair", "Iyer", "Khan", "Reddy",
        "Joshi", "Malhotra", "Sen", "Verma", "Bose", "Pillai", "Gupta", "Chopra", "Menon", "Singh"
    ];
    private static readonly string[] Subjects = ["English", "Mathematics", "Science", "Social Studies", "Computer Science"];

    private const string DemoSlug = "demo-school";
    private const string RiverstoneSlug = "riverstone";

    public static void Seed(AppDbContext db)
    {
        var (demoSchool, riverstone, riverstoneCreated) = UpgradeSchoolIdentities(db);
        EnsureAdmin(db, demoSchool.Id, "Priya Sharma", "admin@schoolpro.local", "Showcase-Local-Admin-2026!");
        EnsureAdmin(db, demoSchool.Id, "Demo School Admin", "admin@demoschool.local", "Showcase-Local-DemoAdmin-2026!");
        EnsureAdmin(db, riverstone.Id, "Aarav Khanna", "admin@schooly.local", "Showcase-Local-RiverstoneAdmin-2026!");

        var demoTeacher = GetTeacherId(db, demoSchool.Id);
        var riverstoneTeacher = GetTeacherId(db, riverstone.Id);
        if (riverstoneCreated)
            MoveExistingSectionsToSchoolY(db, demoSchool.Id, riverstone.Id, riverstoneTeacher);

        RemoveLegacySchoolXMemberships(db, demoSchool.Id, riverstone.Id);
        SeedSchool(db, demoSchool.Id, demoTeacher, SchoolXSections);
        SeedSchool(db, riverstone.Id, riverstoneTeacher, SchoolYSections);
        DemoTimetableSeeder.Seed(db, demoSchool, SchoolXSections);
        DemoTimetableSeeder.Seed(db, riverstone, SchoolYSections);
    }

    private static (School Demo, School Riverstone, bool RiverstoneCreated) UpgradeSchoolIdentities(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        var demo = db.Schools.SingleOrDefault(item => item.Slug == DemoSlug);
        var previousX = db.Schools.SingleOrDefault(item => item.Slug == "school-x");
        var previousY = db.Schools.SingleOrDefault(item => item.Slug == "school-y");
        var riverstone = db.Schools.SingleOrDefault(item => item.Slug == RiverstoneSlug);

        if (demo is not null && previousX is not null)
            MergeEmptyDemoWorkspace(db, demo, previousX);

        if (riverstone is not null && previousY is not null)
            throw new InvalidOperationException("Both School Y and Riverstone already exist. Resolve the duplicate demo workspace before seeding.");

        demo = previousX ?? demo ?? db.Schools.SingleOrDefault(item => item.Id == 1 && item.Slug == "aj-university");
        riverstone ??= previousY;
        var riverstoneCreated = riverstone is null;
        demo = ApplySchoolBrand(db, demo, "Demo School", DemoSlug, "/school-x-logo.svg", "/showcase-campus.svg", "#092650", "#ffbf19");
        riverstone = ApplySchoolBrand(db, riverstone, "Riverstone International School", RiverstoneSlug, "/school-y-logo.svg", "/showcase-campus.svg", "#282063", "#63dfd8");

        var riverstoneTeacher = db.Users.SingleOrDefault(item => item.Email == "teacher@schooly.local" && item.FullName == "School Y Demo Teacher");
        if (riverstoneTeacher is not null) riverstoneTeacher.FullName = "Riverstone Demo Teacher";
        db.SaveChanges();
        transaction.Commit();
        return (demo, riverstone, riverstoneCreated);
    }

    private static void MergeEmptyDemoWorkspace(AppDbContext db, School placeholder, School destination)
    {
        var id = placeholder.Id;
        if (db.Classes.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.Students.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.Attendance.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.Fees.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.Grades.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.TimetableSlots.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.Assessments.IgnoreQueryFilters().Any(item => item.SchoolId == id) ||
            db.AssessmentResults.IgnoreQueryFilters().Any(item => item.SchoolId == id))
            throw new InvalidOperationException("Demo School contains school records. Merge its data before replacing the placeholder.");

        var campuses = db.Campuses.IgnoreQueryFilters().Where(item => item.SchoolId == id).ToList();
        var years = db.AcademicYears.IgnoreQueryFilters().Where(item => item.SchoolId == id).ToList();
        if (campuses.Any(item => item.Code != "MAIN" || item.Name != "Main Campus") ||
            years.Any(item => item.Name != placeholder.AcademicYear))
            throw new InvalidOperationException("Demo School contains a custom campus or academic year. Merge its data before replacing the placeholder.");

        var destinationRoles = db.SchoolMemberships.Where(item => item.SchoolId == destination.Id)
            .ToDictionary(item => item.UserId, item => item.Role);
        foreach (var membership in db.SchoolMemberships.Where(item => item.SchoolId == id).ToList())
        {
            if (destinationRoles.TryGetValue(membership.UserId, out var role))
            {
                if (role != membership.Role)
                    throw new InvalidOperationException("A Demo School account has conflicting roles in the two workspaces.");
            }
            else
            {
                db.SchoolMemberships.Add(new SchoolMembership
                {
                    UserId = membership.UserId,
                    SchoolId = destination.Id,
                    Role = membership.Role
                });
            }
        }

        db.Campuses.RemoveRange(campuses);
        db.AcademicYears.RemoveRange(years);
        db.Schools.Remove(placeholder);
        db.SaveChanges();
        destination.Hostname ??= placeholder.Hostname;
    }

    private static School ApplySchoolBrand(AppDbContext db, School? school, string name, string slug, string logo, string photo, string primary, string accent)
    {
        if (school is null)
        {
            school = new School();
            db.Schools.Add(school);
        }
        school.Name = name;
        school.Slug = slug;
        school.LogoUrl = logo;
        school.PhotoUrl = photo;
        school.PrimaryColor = primary;
        school.AccentColor = accent;
        return school;
    }

    private static void RemoveLegacySchoolXMemberships(AppDbContext db, int schoolXId, int schoolYId)
    {
        // Older SQLite startup code copied every school account into School X.
        var copiedMemberships = db.SchoolMemberships
            .Where(membership => membership.SchoolId == schoolXId &&
                db.SchoolMemberships.Any(other => other.SchoolId == schoolYId && other.UserId == membership.UserId) &&
                (membership.Role == UserRole.Admin && membership.User.Email == "admin@schooly.local" ||
                 membership.Role == UserRole.Teacher && membership.User.Email == "teacher@schooly.local" &&
                    !db.Classes.IgnoreQueryFilters().Any(item => item.SchoolId == schoolXId && item.TeacherId == membership.UserId) ||
                 membership.Role == UserRole.Parent && membership.User.Email.StartsWith("parent.") &&
                    membership.User.Email.EndsWith("@schooly.local") &&
                    !db.Students.IgnoreQueryFilters().Any(item => item.SchoolId == schoolXId && item.ParentId == membership.UserId)))
            .ToList();
        db.SchoolMemberships.RemoveRange(copiedMemberships);
        db.SaveChanges();
    }

    private static void EnsureAdmin(AppDbContext db, int schoolId, string name, string email, string password)
    {
        var admin = db.Users.IgnoreQueryFilters().SingleOrDefault(item => item.Email == email);
        if (admin is null)
        {
            admin = new User { FullName = name, Email = email, PasswordHash = PasswordHasher.Hash(password), Role = UserRole.Admin };
            db.Users.Add(admin);
            db.SaveChanges();
        }
        if (!db.SchoolMemberships.IgnoreQueryFilters().Any(item => item.UserId == admin.Id && item.SchoolId == schoolId))
        {
            db.SchoolMemberships.Add(new SchoolMembership { UserId = admin.Id, SchoolId = schoolId, Role = UserRole.Admin });
            db.SaveChanges();
        }
    }

    private static void SeedSchool(AppDbContext db, int schoolId, int teacherId, IReadOnlyCollection<char> sections)
    {
        // Established demo workspaces are editable. Replaying sample data can undo transfers or invent prior marks.
        if (db.AssessmentResults.IgnoreQueryFilters().Any(result => result.SchoolId == schoolId &&
            result.Assessment.Name == "Term examination" && result.Assessment.Status == AssessmentStatus.Published))
            return;

        var classes = EnsureClasses(db, schoolId, teacherId, sections);
        MigrateParentEmails(db, schoolId);
        var students = EnsureStudents(db, schoolId, classes);
        EnsureAttendance(db, schoolId, teacherId, students);
        EnsureAcademicYearData(db, schoolId, teacherId, students, classes);
    }

    private static void MoveExistingSectionsToSchoolY(AppDbContext db, int schoolXId, int schoolYId, int teacherYId)
    {
        var schoolYClasses = db.Classes.IgnoreQueryFilters().Where(item => item.SchoolId == schoolYId)
            .Select(item => new { item.Name, item.Section }).AsEnumerable().Select(item => (item.Name, item.Section)).ToHashSet();
        var classes = db.Classes.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolXId && (item.Section == "C" || item.Section == "D"))
            .AsEnumerable().Where(item => !schoolYClasses.Contains((item.Name, item.Section))).ToList();
        if (classes.Count == 0) return;

        var classIds = classes.Select(item => item.Id).ToArray();
        var students = db.Students.IgnoreQueryFilters().Where(item => classIds.Contains(item.ClassId)).ToList();
        var studentIds = students.Select(item => item.Id).ToArray();
        var parentIds = students.Select(item => item.ParentId).Distinct().ToArray();
        var parents = db.Users.IgnoreQueryFilters().Where(user => parentIds.Contains(user.Id)).ToList();
        var assessments = db.Assessments.IgnoreQueryFilters().Where(item => classIds.Contains(item.ClassId)).ToList();
        var assessmentIds = assessments.Select(item => item.Id).ToArray();

        foreach (var classroom in classes)
        {
            classroom.SchoolId = schoolYId;
            classroom.TeacherId = teacherYId;
            classroom.CampusId = null;
            classroom.AcademicYearId = null;
        }
        foreach (var student in students) student.SchoolId = schoolYId;
        foreach (var row in db.Attendance.IgnoreQueryFilters().Where(item => studentIds.Contains(item.StudentId)).ToList())
        {
            row.SchoolId = schoolYId;
            row.MarkedById = teacherYId;
        }
        foreach (var row in db.Fees.IgnoreQueryFilters().Where(item => studentIds.Contains(item.StudentId)).ToList()) row.SchoolId = schoolYId;
        foreach (var row in db.Grades.IgnoreQueryFilters().Where(item => studentIds.Contains(item.StudentId)).ToList())
        {
            row.SchoolId = schoolYId;
            row.RecordedById = teacherYId;
        }
        foreach (var assessment in assessments) assessment.SchoolId = schoolYId;
        foreach (var row in db.AssessmentResults.IgnoreQueryFilters().Where(item => assessmentIds.Contains(item.AssessmentId)).ToList())
        {
            row.SchoolId = schoolYId;
            row.RecordedById = teacherYId;
        }
        foreach (var row in db.TimetableSlots.IgnoreQueryFilters().Where(item => classIds.Contains(item.ClassId)).ToList())
        {
            row.SchoolId = schoolYId;
            row.TeacherId = teacherYId;
        }
        foreach (var parent in parents)
        {
            var child = students.First(item => item.ParentId == parent.Id);
            parent.Email = $"parent.{child.RollNumber.ToLowerInvariant()}@schooly.local";
            var membership = db.SchoolMemberships.IgnoreQueryFilters().FirstOrDefault(item => item.UserId == parent.Id && item.SchoolId == schoolXId);
            if (membership is not null) db.SchoolMemberships.Remove(membership);
            if (!db.SchoolMemberships.IgnoreQueryFilters().Any(item => item.UserId == parent.Id && item.SchoolId == schoolYId))
                db.SchoolMemberships.Add(new SchoolMembership { UserId = parent.Id, SchoolId = schoolYId, Role = UserRole.Parent });
        }
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private static void EnsureAcademicYearData(
        AppDbContext db,
        int schoolId,
        int teacherId,
        IReadOnlyCollection<Student> students,
        IReadOnlyDictionary<(int Grade, char Section), SchoolClass> classes)
    {
        // Keep one complete, finished school year available alongside the current-year demo data.
        var currentAcademicYear = db.AcademicYears.IgnoreQueryFilters()
            .FirstOrDefault(item => item.SchoolId == schoolId && item.IsCurrent);
        if (currentAcademicYear is null)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var currentYearStart = new DateOnly(today.Month >= 6 ? today.Year : today.Year - 1, 6, 1);
            currentAcademicYear = new AcademicYear
            {
                SchoolId = schoolId,
                Name = $"{currentYearStart.Year}–{currentYearStart.Year + 1}",
                StartsOn = currentYearStart,
                EndsOn = currentYearStart.AddYears(1).AddDays(-1),
                IsCurrent = true
            };
            db.AcademicYears.Add(currentAcademicYear);
            db.SaveChanges();
        }

        var startsOn = currentAcademicYear.StartsOn.AddYears(-1);
        var endsOn = currentAcademicYear.StartsOn.AddDays(-1);
        var yearName = $"{startsOn.Year}–{currentAcademicYear.StartsOn.Year}";

        var historicalYear = db.AcademicYears.IgnoreQueryFilters()
            .FirstOrDefault(item => item.SchoolId == schoolId && item.Name == yearName);
        if (historicalYear is null)
        {
            db.AcademicYears.Add(new AcademicYear
            {
                SchoolId = schoolId,
                Name = yearName,
                StartsOn = startsOn,
                EndsOn = endsOn,
                IsCurrent = false
            });
            db.SaveChanges();
        }

        EnsureHistoricalAttendance(db, schoolId, teacherId, students, startsOn, endsOn);
        EnsureHistoricalFees(db, schoolId, students, startsOn, yearName);
        EnsureHistoricalAssessments(db, schoolId, teacherId, students, classes, startsOn, yearName);
    }

    private static void EnsureHistoricalAttendance(
        AppDbContext db,
        int schoolId,
        int teacherId,
        IReadOnlyCollection<Student> students,
        DateOnly startsOn,
        DateOnly endsOn)
    {
        var dates = SchoolDays(startsOn, endsOn);
        var studentIds = students.Select(item => item.Id).ToArray();
        var existing = db.Attendance.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && studentIds.Contains(item.StudentId) && dates.Contains(item.Date))
            .Select(item => new { item.StudentId, item.Date })
            .AsEnumerable()
            .Select(item => (item.StudentId, item.Date))
            .ToHashSet();
        var records = new List<Attendance>();

        foreach (var student in students)
        foreach (var date in dates)
        {
            if (existing.Contains((student.Id, date))) continue;
            var outcome = Math.Abs((student.Id * 31 + date.DayNumber * 17) % 100);
            records.Add(new Attendance
            {
                SchoolId = schoolId,
                StudentId = student.Id,
                Date = date,
                Status = outcome < 5 ? AttendanceStatus.Absent : outcome < 11 ? AttendanceStatus.Late : AttendanceStatus.Present,
                MarkedById = teacherId
            });
        }

        if (records.Count == 0) return;
        SaveInBatches(db, records);
    }

    private static void EnsureHistoricalFees(
        AppDbContext db,
        int schoolId,
        IReadOnlyCollection<Student> students,
        DateOnly startsOn,
        string yearName)
    {
        var descriptions = Enumerable.Range(1, 4)
            .Select(term => $"Tuition · {yearName} · Term {term}")
            .Append($"Learning resources · {yearName}")
            .ToArray();
        var studentIds = students.Select(item => item.Id).ToArray();
        var existing = db.Fees.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && studentIds.Contains(item.StudentId) && descriptions.Contains(item.Description))
            .Select(item => new { item.StudentId, item.Description })
            .AsEnumerable()
            .Select(item => (item.StudentId, item.Description))
            .ToHashSet();
        var fees = new List<FeeRecord>();

        foreach (var student in students)
        {
            var gradeLevel = student.RollNumber.Length >= 4 && int.TryParse(student.RollNumber.AsSpan(2, 2), out var parsedGrade)
                ? parsedGrade
                : 5;
            for (var term = 1; term <= 4; term++)
            {
                var description = $"Tuition · {yearName} · Term {term}";
                if (existing.Contains((student.Id, description))) continue;
                var pendingThreshold = term == 4 ? 22 : 14;
                var isPending = Math.Abs((student.Id * 19 + term * 37) % 100) < pendingThreshold;
                fees.Add(new FeeRecord
                {
                    SchoolId = schoolId,
                    StudentId = student.Id,
                    Description = description,
                    Amount = 14000 + gradeLevel * 250,
                    DueDate = startsOn.AddMonths((term - 1) * 3).AddDays(14),
                    Status = isPending ? FeeStatus.Pending : FeeStatus.Paid
                });
            }

            var resources = $"Learning resources · {yearName}";
            if (!existing.Contains((student.Id, resources)))
            {
                fees.Add(new FeeRecord
                {
                    SchoolId = schoolId,
                    StudentId = student.Id,
                    Description = resources,
                    Amount = 4250,
                    DueDate = startsOn.AddMonths(1).AddDays(14),
                    Status = Math.Abs(student.Id * 13 % 100) < 12 ? FeeStatus.Pending : FeeStatus.Paid
                });
            }
        }

        if (fees.Count == 0) return;
        SaveInBatches(db, fees);
    }

    private static void EnsureHistoricalAssessments(
        AppDbContext db,
        int schoolId,
        int teacherId,
        IReadOnlyCollection<Student> students,
        IReadOnlyDictionary<(int Grade, char Section), SchoolClass> classes,
        DateOnly startsOn,
        string yearName)
    {
        var termNames = Enumerable.Range(1, 3).Select(term => $"{yearName} Term {term}").ToArray();
        var classIds = classes.Values.Select(item => item.Id).ToArray();
        var existingAssessments = db.Assessments.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && classIds.Contains(item.ClassId) && termNames.Contains(item.Term))
            .ToList();
        var assessmentKeys = existingAssessments
            .Select(item => (item.ClassId, item.Term, item.Subject))
            .ToHashSet();
        var schedule = new[]
        {
            (Term: termNames[0], MonthOffset: 2, Day: 15),
            (Term: termNames[1], MonthOffset: 6, Day: 15),
            (Term: termNames[2], MonthOffset: 10, Day: 15)
        };
        var newAssessments = new List<Assessment>();

        foreach (var classroom in classes.Values)
        foreach (var (term, monthOffset, day) in schedule)
        foreach (var subject in Subjects)
        {
            if (assessmentKeys.Contains((classroom.Id, term, subject))) continue;
            newAssessments.Add(new Assessment
            {
                SchoolId = schoolId,
                ClassId = classroom.Id,
                Name = "Term examination",
                Subject = subject,
                Term = term,
                Date = startsOn.AddMonths(monthOffset).AddDays(day - 1),
                MaximumScore = 100,
                Status = AssessmentStatus.Published
            });
        }

        if (newAssessments.Count > 0)
        {
            SaveInBatches(db, newAssessments);
        }

        var assessments = db.Assessments.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && classIds.Contains(item.ClassId) && termNames.Contains(item.Term))
            .ToList();
        var assessmentIds = assessments.Select(item => item.Id).ToArray();
        var existingResults = db.AssessmentResults.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && assessmentIds.Contains(item.AssessmentId))
            .Select(item => new { item.AssessmentId, item.StudentId })
            .AsEnumerable()
            .Select(item => (item.AssessmentId, item.StudentId))
            .ToHashSet();
        var results = new List<AssessmentResult>();
        var grades = new List<Grade>();
        var studentIds = students.Select(item => item.Id).ToArray();
        var existingGrades = db.Grades.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && studentIds.Contains(item.StudentId) && termNames.Contains(item.Term))
            .Select(item => new { item.StudentId, item.Subject, item.Term })
            .AsEnumerable()
            .Select(item => (item.StudentId, item.Subject, item.Term))
            .ToHashSet();

        foreach (var assessment in assessments)
        {
            var termIndex = Array.IndexOf(termNames, assessment.Term) + 1;
            var subjectIndex = Array.IndexOf(Subjects, assessment.Subject);
            foreach (var student in students.Where(item => item.ClassId == assessment.ClassId))
            {
                var score = DemoScore(student.Id, termIndex, subjectIndex);
                if (!existingResults.Contains((assessment.Id, student.Id)))
                {
                    results.Add(new AssessmentResult
                    {
                        SchoolId = schoolId,
                        AssessmentId = assessment.Id,
                        StudentId = student.Id,
                        Score = score,
                        Remarks = score >= 90 ? "Excellent understanding" : score < 60 ? "Keep practicing core concepts" : null,
                        RecordedById = teacherId
                    });
                }

                var gradeTerm = $"{yearName} Term {termIndex}";
                if (termIndex > 0 && subjectIndex >= 0 && !existingGrades.Contains((student.Id, assessment.Subject, gradeTerm)))
                {
                    grades.Add(new Grade
                    {
                        SchoolId = schoolId,
                        StudentId = student.Id,
                        Subject = assessment.Subject,
                        Term = gradeTerm,
                        Score = score,
                        RecordedById = teacherId
                    });
                    existingGrades.Add((student.Id, assessment.Subject, gradeTerm));
                }
            }
        }

        if (results.Count > 0)
        {
            SaveInBatches(db, results);
        }
        if (grades.Count > 0)
        {
            SaveInBatches(db, grades);
        }
    }

    private static decimal DemoScore(int studentId, int termIndex, int subjectIndex)
    {
        var variation = Math.Abs((studentId * 31 + termIndex * 17 + subjectIndex * 23) % 46);
        var termAdjustment = Math.Min(8, Math.Max(0, (termIndex - 1) * 3));
        return Math.Min(100, 52 + variation + termAdjustment);
    }

    private static void SaveInBatches<TEntity>(AppDbContext db, IReadOnlyCollection<TEntity> entities)
        where TEntity : class
    {
        const int batchSize = 500;
        foreach (var batch in entities.Chunk(batchSize))
        {
            db.Set<TEntity>().AddRange(batch);
            db.SaveChanges();

            // Keep the startup seeder's change tracker bounded on small Render instances.
            foreach (var entity in batch) db.Entry(entity).State = EntityState.Detached;
        }
    }

    private static List<DateOnly> SchoolDays(DateOnly startsOn, DateOnly endsOn)
    {
        var dates = new List<DateOnly>();
        for (var date = startsOn; date <= endsOn; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) dates.Add(date);
        }
        return dates;
    }

    private static int GetTeacherId(AppDbContext db, int schoolId)
    {
        var teacher = db.SchoolMemberships.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && item.Role == UserRole.Teacher)
            .Select(item => (int?)item.UserId)
            .FirstOrDefault();

        if (teacher is int teacherId) return teacherId;

        var schoolSlug = db.Schools.IgnoreQueryFilters().Where(item => item.Id == schoolId).Select(item => item.Slug).First();
        var user = new User
        {
            FullName = schoolSlug == DemoSlug ? "Demo School Teacher" : "Riverstone Demo Teacher",
            Email = schoolSlug == DemoSlug ? "teacher@schoolx.local" : "teacher@schooly.local",
            PasswordHash = PasswordHasher.Hash("Showcase-Local-Teacher-2026!"),
            Role = UserRole.Teacher
        };
        db.Users.Add(user);
        db.SchoolMemberships.Add(new SchoolMembership
        {
            User = user,
            SchoolId = schoolId,
            Role = UserRole.Teacher
        });
        db.SaveChanges();
        return user.Id;
    }

    private static Dictionary<(int Grade, char Section), SchoolClass> EnsureClasses(
        AppDbContext db,
        int schoolId,
        int teacherId,
        IReadOnlyCollection<char> sections)
    {
        var classes = db.Classes.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId)
            .ToList()
            .Where(item => TryReadClass(item.Name, item.Section, out _))
            .ToDictionary(item => ReadClass(item.Name, item.Section));

        foreach (var grade in Grades)
        foreach (var section in sections)
        {
            if (classes.ContainsKey((grade, section))) continue;

            var classroom = new SchoolClass
            {
                SchoolId = schoolId,
                Name = $"Grade {grade}",
                Section = section.ToString(),
                TeacherId = teacherId
            };
            db.Classes.Add(classroom);
            classes.Add((grade, section), classroom);
        }

        db.SaveChanges();
        return classes;
    }

    private static List<Student> EnsureStudents(
        AppDbContext db,
        int schoolId,
        IReadOnlyDictionary<(int Grade, char Section), SchoolClass> classes)
    {
        var students = db.Students.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId)
            .ToList();
        var parents = db.Users.ToDictionary(user => user.Email, StringComparer.OrdinalIgnoreCase);

        foreach (var (key, classroom) in classes.OrderBy(item => item.Key.Grade).ThenBy(item => item.Key.Section))
        {
            var inClass = students.Where(student => student.ClassId == classroom.Id).ToList();
            for (var number = inClass.Count + 1; number <= StudentsPerSection; number++)
            {
                var firstName = FirstNames[(number - 1) % FirstNames.Length];
                var lastName = LastNames[(key.Grade + key.Section + number) % LastNames.Length];
                var fullName = $"{firstName} {lastName}";
                var rollNumber = $"AJ{key.Grade:D2}{key.Section}{number:D3}";
                var email = ParentEmail(rollNumber, schoolId);

                if (!parents.TryGetValue(email, out var parent))
                {
                    parent = new User
                    {
                        FullName = $"Parent of {fullName}",
                        Email = email,
                        PasswordHash = PasswordHasher.Hash(ParentPassword),
                        Role = UserRole.Parent
                    };
                    parents.Add(email, parent);
                    db.Users.Add(parent);
                    db.SchoolMemberships.Add(new SchoolMembership
                    {
                        User = parent,
                        SchoolId = schoolId,
                        Role = UserRole.Parent
                    });
                }

                var student = new Student
                {
                    SchoolId = schoolId,
                    FullName = fullName,
                    RollNumber = rollNumber,
                    ClassId = classroom.Id,
                    Parent = parent
                };
                db.Students.Add(student);
                students.Add(student);
            }
        }

        db.SaveChanges();
        return students;
    }

    private static void MigrateParentEmails(AppDbContext db, int schoolId)
    {
        var students = db.Students.IgnoreQueryFilters()
            .Include(student => student.Parent)
            .Where(student => student.SchoolId == schoolId)
            .ToList();
        var legacyStudents = students
            .Where(student => student.Parent.Email.Equals("parent@schoolpro.local", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var student in legacyStudents)
        {
            var email = ParentEmail(student.RollNumber, schoolId);
            var parent = db.Users.FirstOrDefault(user => user.Email == email);
            if (parent is null)
            {
                parent = student.Parent.Email.Equals("parent@schoolpro.local", StringComparison.OrdinalIgnoreCase)
                    ? student.Parent
                    : new User
                    {
                        PasswordHash = PasswordHasher.Hash(ParentPassword),
                        Role = UserRole.Parent
                    };
                parent.FullName = $"Parent of {student.FullName}";
                parent.Email = email;
                if (parent.Id == 0)
                {
                    db.Users.Add(parent);
                    db.SchoolMemberships.Add(new SchoolMembership
                    {
                        User = parent,
                        SchoolId = schoolId,
                        Role = UserRole.Parent
                    });
                }
                student.Parent = parent;
            }
            else if (parent.Id != student.ParentId)
            {
                student.Parent = parent;
            }
        }

        var updates = students
            .Where(student => student.Parent.Email.EndsWith("@schoolx.local", StringComparison.OrdinalIgnoreCase) || student.Parent.Email.EndsWith("@schooly.local", StringComparison.OrdinalIgnoreCase) || student.Parent.Email.EndsWith("@ajuniversity.local", StringComparison.OrdinalIgnoreCase))
            .Select(student => (student.Parent, Email: ParentEmail(student.RollNumber, schoolId)))
            .Where(item => !item.Parent.Email.Equals(item.Email, StringComparison.OrdinalIgnoreCase))
            .GroupBy(item => item.Parent.Id)
            .Select(group => group.First())
            .ToList();

        foreach (var (parent, email) in updates)
        {
            var existing = db.Users.Any(user => user.Id != parent.Id && user.Email == email);
            if (!existing) parent.Email = email;
        }

        if (updates.Count > 0) db.SaveChanges();
    }

    private static string ParentEmail(string rollNumber, int schoolId) =>
        $"parent.{rollNumber.ToLowerInvariant()}@{(schoolId == 1 ? "schoolx.local" : "schooly.local")}";

    private static void EnsureAttendance(AppDbContext db, int schoolId, int teacherId, List<Student> students)
    {
        var dates = GetRecentSchoolDays(DateOnly.FromDateTime(DateTime.Today), AttendanceDays);
        var dateSet = dates.ToHashSet();
        var studentIds = students.Select(item => item.Id).ToArray();
        var existing = db.Attendance.IgnoreQueryFilters()
            .Where(item => item.SchoolId == schoolId && studentIds.Contains(item.StudentId) && dateSet.Contains(item.Date))
            .Select(item => new { item.StudentId, item.Date })
            .AsEnumerable()
            .Select(item => (item.StudentId, item.Date))
            .ToHashSet();
        var records = new List<Attendance>();

        foreach (var student in students)
        foreach (var date in dates)
        {
            if (existing.Contains((student.Id, date))) continue;

            var outcome = Math.Abs((student.Id * 31 + date.DayNumber * 17) % 100);
            var status = outcome < 6
                ? AttendanceStatus.Absent
                : outcome < 12 ? AttendanceStatus.Late : AttendanceStatus.Present;
            records.Add(new Attendance
            {
                SchoolId = schoolId,
                StudentId = student.Id,
                Date = date,
                Status = status,
                MarkedById = teacherId
            });
        }

        if (records.Count == 0) return;
        SaveInBatches(db, records);
    }

    private static List<DateOnly> GetRecentSchoolDays(DateOnly endDate, int count)
    {
        var schoolDays = new List<DateOnly>(count);
        for (var date = endDate; schoolDays.Count < count; date = date.AddDays(-1))
        {
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            schoolDays.Add(date);
        }
        return schoolDays;
    }

    private static bool TryReadClass(string name, string section, out (int Grade, char Section) key)
    {
        key = default;
        if (!name.StartsWith("Grade ", StringComparison.Ordinal) || section.Length != 1) return false;
        if (!int.TryParse(name.AsSpan("Grade ".Length), out var grade) || !Grades.Contains(grade)) return false;
        var sectionCode = char.ToUpperInvariant(section[0]);
        if (!SchoolXSections.Contains(sectionCode) && !SchoolYSections.Contains(sectionCode)) return false;
        key = (grade, sectionCode);
        return true;
    }

    private static (int Grade, char Section) ReadClass(string name, string section)
    {
        TryReadClass(name, section, out var key);
        return key;
    }
}
