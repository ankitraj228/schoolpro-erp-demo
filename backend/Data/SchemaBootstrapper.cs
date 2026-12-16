using Microsoft.EntityFrameworkCore;
namespace SchoolPro.Api.Data;

public static class SchemaBootstrapper
{
    public static void Apply(AppDbContext db)
    {
        var hasMemberships = db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'SchoolMemberships'")
            .AsEnumerable().Single() > 0;
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS Schools (
                Id INTEGER NOT NULL CONSTRAINT PK_Schools PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Slug TEXT NOT NULL,
                LogoUrl TEXT NULL,
                PrimaryColor TEXT NOT NULL,
                AccentColor TEXT NOT NULL,
                AcademicYear TEXT NOT NULL,
                Locale TEXT NOT NULL,
                IsActive INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Schools_Slug ON Schools (Slug);
            CREATE TABLE IF NOT EXISTS SchoolMemberships (
                UserId INTEGER NOT NULL,
                SchoolId INTEGER NOT NULL,
                Role TEXT NOT NULL,
                CONSTRAINT PK_SchoolMemberships PRIMARY KEY (UserId, SchoolId),
                CONSTRAINT FK_SchoolMemberships_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
                CONSTRAINT FK_SchoolMemberships_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE CASCADE
            );
            CREATE TABLE IF NOT EXISTS Campuses (
                Id INTEGER NOT NULL CONSTRAINT PK_Campuses PRIMARY KEY AUTOINCREMENT,
                SchoolId INTEGER NOT NULL, Name TEXT NOT NULL, Code TEXT NOT NULL, IsActive INTEGER NOT NULL,
                CONSTRAINT FK_Campuses_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE RESTRICT
            );
            CREATE TABLE IF NOT EXISTS AcademicYears (
                Id INTEGER NOT NULL CONSTRAINT PK_AcademicYears PRIMARY KEY AUTOINCREMENT,
                SchoolId INTEGER NOT NULL, Name TEXT NOT NULL, StartsOn TEXT NOT NULL, EndsOn TEXT NOT NULL, IsCurrent INTEGER NOT NULL,
                CONSTRAINT FK_AcademicYears_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE RESTRICT
            );
            """);

        EnsureColumn(db, "Schools", "PhotoUrl", "TEXT NULL");
        EnsureColumn(db, "Schools", "Hostname", "TEXT NULL");
        db.Database.ExecuteSqlRaw("CREATE UNIQUE INDEX IF NOT EXISTS IX_Schools_Hostname ON Schools (Hostname);");

        EnsureColumn(db, "Users", "IsPlatformAdmin", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(db, "Users", "RequiresPasswordSetup", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(db, "Users", "AuthVersion", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(db, "Users", "EmailVerifiedAt", "TEXT NULL");
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS PasswordChallenges (
                UserId INTEGER NOT NULL PRIMARY KEY,
                SchoolId INTEGER NOT NULL,
                RequestId TEXT NOT NULL,
                Version TEXT NOT NULL,
                InviteHash TEXT NULL,
                InviteExpiresAt TEXT NULL,
                SecretHash TEXT NULL,
                ExpiresAt TEXT NULL,
                LastSentAt TEXT NULL,
                Attempts INTEGER NOT NULL,
                Verified INTEGER NOT NULL,
                FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
                FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_PasswordChallenges_RequestId ON PasswordChallenges (RequestId);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_PasswordChallenges_InviteHash ON PasswordChallenges (InviteHash);
            CREATE INDEX IF NOT EXISTS IX_PasswordChallenges_SchoolId ON PasswordChallenges (SchoolId);
            """);
        foreach (var table in new[] { "Classes", "Students", "Attendance", "Fees", "Grades" })
            EnsureColumn(db, table, "SchoolId", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumn(db, "Classes", "CampusId", "INTEGER NULL");
        EnsureColumn(db, "Classes", "AcademicYearId", "INTEGER NULL");
        EnsureColumn(db, "Attendance", "PeriodNumber", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(db, "Students", "DateOfBirth", "TEXT NULL");
        EnsureColumn(db, "Students", "MedicalNotes", "TEXT NULL");

        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS TimetableSlots (
                Id INTEGER NOT NULL CONSTRAINT PK_TimetableSlots PRIMARY KEY AUTOINCREMENT,
                SchoolId INTEGER NOT NULL, ClassId INTEGER NOT NULL, TeacherId INTEGER NOT NULL,
                DayOfWeek TEXT NOT NULL, PeriodNumber INTEGER NOT NULL, Subject TEXT NOT NULL, Room TEXT NULL,
                StartsAt TEXT NOT NULL, EndsAt TEXT NOT NULL,
                CONSTRAINT FK_TimetableSlots_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_TimetableSlots_Classes_ClassId FOREIGN KEY (ClassId) REFERENCES Classes (Id) ON DELETE CASCADE,
                CONSTRAINT FK_TimetableSlots_Users_TeacherId FOREIGN KEY (TeacherId) REFERENCES Users (Id) ON DELETE RESTRICT
            );
            CREATE TABLE IF NOT EXISTS Assessments (
                Id INTEGER NOT NULL CONSTRAINT PK_Assessments PRIMARY KEY AUTOINCREMENT,
                SchoolId INTEGER NOT NULL, ClassId INTEGER NOT NULL, Name TEXT NOT NULL, Subject TEXT NOT NULL,
                Term TEXT NOT NULL, Date TEXT NOT NULL, MaximumScore TEXT NOT NULL, Status TEXT NOT NULL,
                CONSTRAINT FK_Assessments_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_Assessments_Classes_ClassId FOREIGN KEY (ClassId) REFERENCES Classes (Id) ON DELETE CASCADE
            );
            CREATE TABLE IF NOT EXISTS AssessmentResults (
                Id INTEGER NOT NULL CONSTRAINT PK_AssessmentResults PRIMARY KEY AUTOINCREMENT,
                SchoolId INTEGER NOT NULL, AssessmentId INTEGER NOT NULL, StudentId INTEGER NOT NULL,
                Score TEXT NOT NULL, Remarks TEXT NULL, RecordedById INTEGER NOT NULL,
                CONSTRAINT FK_AssessmentResults_Schools_SchoolId FOREIGN KEY (SchoolId) REFERENCES Schools (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_AssessmentResults_Assessments_AssessmentId FOREIGN KEY (AssessmentId) REFERENCES Assessments (Id) ON DELETE CASCADE,
                CONSTRAINT FK_AssessmentResults_Students_StudentId FOREIGN KEY (StudentId) REFERENCES Students (Id) ON DELETE CASCADE
            );
            """);

        db.Database.ExecuteSqlRaw("""
            INSERT OR IGNORE INTO Schools (Id, Name, Slug, LogoUrl, PrimaryColor, AccentColor, AcademicYear, Locale, IsActive)
            VALUES (1, 'AJ UNIVERSITY', 'aj-university', NULL, '#1d4ed8', '#ffffff', '2026–2027', 'en-IN', 1);
            UPDATE Schools
            SET Name = 'AJ UNIVERSITY', Slug = 'aj-university', PrimaryColor = '#1d4ed8', AccentColor = '#ffffff'
            WHERE Id = 1 AND Name IN ('SchoolPro Academy', 'SchoolPro');
            DROP INDEX IF EXISTS IX_Classes_Name_Section;
            DROP INDEX IF EXISTS IX_Students_RollNumber;
            DROP INDEX IF EXISTS IX_Attendance_StudentId_Date;
            DROP INDEX IF EXISTS IX_Attendance_SchoolId_StudentId_Date;
            DROP INDEX IF EXISTS IX_Grades_StudentId_Subject_Term;
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Classes_SchoolId_Name_Section ON Classes (SchoolId, Name, Section);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Students_SchoolId_RollNumber ON Students (SchoolId, RollNumber);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Attendance_SchoolId_StudentId_Date_PeriodNumber ON Attendance (SchoolId, StudentId, Date, PeriodNumber);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Grades_SchoolId_StudentId_Subject_Term ON Grades (SchoolId, StudentId, Subject, Term);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Campuses_SchoolId_Code ON Campuses (SchoolId, Code);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_AcademicYears_SchoolId_Name ON AcademicYears (SchoolId, Name);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_AcademicYears_SchoolId_Current ON AcademicYears (SchoolId) WHERE IsCurrent = 1;
            CREATE UNIQUE INDEX IF NOT EXISTS IX_TimetableSlots_SchoolId_ClassId_DayOfWeek_PeriodNumber ON TimetableSlots (SchoolId, ClassId, DayOfWeek, PeriodNumber);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_TimetableSlots_SchoolId_TeacherId_DayOfWeek_PeriodNumber ON TimetableSlots (SchoolId, TeacherId, DayOfWeek, PeriodNumber);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_TimetableSlots_SchoolId_Room_DayOfWeek_PeriodNumber ON TimetableSlots (SchoolId, Room, DayOfWeek, PeriodNumber);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Assessments_SchoolId_ClassId_Term_Subject_Name ON Assessments (SchoolId, ClassId, Term, Subject, Name);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_AssessmentResults_SchoolId_AssessmentId_StudentId ON AssessmentResults (SchoolId, AssessmentId, StudentId);
            CREATE INDEX IF NOT EXISTS IX_TimetableSlots_ClassId ON TimetableSlots (ClassId);
            CREATE INDEX IF NOT EXISTS IX_Assessments_ClassId ON Assessments (ClassId);
            CREATE INDEX IF NOT EXISTS IX_AssessmentResults_StudentId ON AssessmentResults (StudentId);
            """);

        if (!hasMemberships)
        {
            db.Database.ExecuteSqlRaw("""
                INSERT OR IGNORE INTO SchoolMemberships (UserId, SchoolId, Role)
                SELECT Id, 1, Role FROM Users WHERE IsPlatformAdmin = 0;
                """);
        }

        db.ChangeTracker.Clear();
    }

    private static void EnsureColumn(AppDbContext db, string table, string column, string definition)
    {
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != System.Data.ConnectionState.Open;
        if (shouldClose) connection.Open();
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info('{table}')";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.GetString(1).Equals(column, StringComparison.OrdinalIgnoreCase)) return;
            }
            reader.Close();
            using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}";
            alter.ExecuteNonQuery();
        }
        finally
        {
            if (shouldClose) connection.Close();
        }
    }
}
