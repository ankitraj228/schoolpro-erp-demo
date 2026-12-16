using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, TenantContext tenant) : DbContext(options)
{
    public DbSet<School> Schools => Set<School>();
    public DbSet<Campus> Campuses => Set<Campus>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<SchoolMembership> SchoolMemberships => Set<SchoolMembership>();
    public DbSet<PasswordChallenge> PasswordChallenges => Set<PasswordChallenge>();
    public DbSet<User> Users => Set<User>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<FeeRecord> Fees => Set<FeeRecord>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<TimetableSlot> TimetableSlots => Set<TimetableSlot>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<AssessmentResult> AssessmentResults => Set<AssessmentResult>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTenantScope();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantScope();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<School>(entity =>
        {
            entity.Property(school => school.Name).HasMaxLength(120);
            entity.Property(school => school.Slug).HasMaxLength(80);
            entity.Property(school => school.LogoUrl).HasMaxLength(500);
            entity.Property(school => school.PhotoUrl).HasMaxLength(500);
            entity.Property(school => school.Hostname).HasMaxLength(253);
            entity.HasIndex(school => school.Hostname).IsUnique();
            entity.Property(school => school.PrimaryColor).HasMaxLength(7);
            entity.Property(school => school.AccentColor).HasMaxLength(7);
            entity.Property(school => school.AcademicYear).HasMaxLength(20);
            entity.Property(school => school.Locale).HasMaxLength(12);
            entity.HasIndex(school => school.Slug).IsUnique();
        });

        modelBuilder.Entity<SchoolMembership>(entity =>
        {
            entity.HasKey(membership => new { membership.UserId, membership.SchoolId });
            entity.Property(membership => membership.Role).HasConversion<string>().HasMaxLength(16);
            entity.HasOne(membership => membership.User).WithMany(user => user.Memberships)
                .HasForeignKey(membership => membership.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(membership => membership.School).WithMany(school => school.Memberships)
                .HasForeignKey(membership => membership.SchoolId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Campus>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(100);
            entity.Property(item => item.Code).HasMaxLength(24);
            entity.HasIndex(item => new { item.SchoolId, item.Code }).IsUnique();
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany(school => school.Campuses)
                .HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AcademicYear>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(24);
            entity.HasIndex(item => new { item.SchoolId, item.Name }).IsUnique();
            entity.HasIndex(item => item.SchoolId).IsUnique().HasFilter("\"IsCurrent\" = TRUE");
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany(school => school.AcademicYears)
                .HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PasswordChallenge>(entity =>
        {
            entity.HasKey(item => item.UserId);
            entity.Property(item => item.UserId).ValueGeneratedNever();
            entity.Property(item => item.Version).IsConcurrencyToken();
            entity.Property(item => item.InviteHash).HasMaxLength(64);
            entity.Property(item => item.SecretHash).HasMaxLength(64);
            entity.HasIndex(item => item.RequestId).IsUnique();
            entity.HasIndex(item => item.InviteHash).IsUnique();
            entity.HasOne<User>().WithOne().HasForeignKey<PasswordChallenge>(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<School>().WithMany().HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(user => user.FullName).HasMaxLength(120);
            entity.Property(user => user.Email).HasMaxLength(160);
            entity.Property(user => user.Role).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<SchoolClass>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(40);
            entity.Property(item => item.Section).HasMaxLength(8);
            entity.HasIndex(item => new { item.SchoolId, item.Name, item.Section }).IsUnique();
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany().HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Teacher)
                .WithMany(user => user.Classes)
                .HasForeignKey(item => item.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Campus).WithMany(campus => campus.Classes)
                .HasForeignKey(item => item.CampusId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.AcademicYear).WithMany(year => year.Classes)
                .HasForeignKey(item => item.AcademicYearId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Student>(entity =>
        {
            entity.Property(student => student.FullName).HasMaxLength(120);
            entity.Property(student => student.RollNumber).HasMaxLength(20);
            entity.Property(student => student.MedicalNotes).HasMaxLength(2000);
            entity.HasIndex(student => new { student.SchoolId, student.RollNumber }).IsUnique();
            entity.HasQueryFilter(student => student.SchoolId == tenant.SchoolId);
            entity.HasOne(student => student.School).WithMany().HasForeignKey(student => student.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(student => student.Class)
                .WithMany(item => item.Students)
                .HasForeignKey(student => student.ClassId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(student => student.Parent)
                .WithMany(user => user.Children)
                .HasForeignKey(student => student.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Attendance>(entity =>
        {
            entity.Property(row => row.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(row => new { row.SchoolId, row.StudentId, row.Date, row.PeriodNumber }).IsUnique();
            entity.HasQueryFilter(row => row.SchoolId == tenant.SchoolId);
            entity.HasOne(row => row.School).WithMany().HasForeignKey(row => row.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(row => row.Student)
                .WithMany(student => student.AttendanceRecords)
                .HasForeignKey(row => row.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TimetableSlot>(entity =>
        {
            entity.Property(item => item.Subject).HasMaxLength(60);
            entity.Property(item => item.Room).HasMaxLength(40);
            entity.Property(item => item.DayOfWeek).HasConversion<string>().HasMaxLength(12);
            entity.HasIndex(item => new { item.SchoolId, item.ClassId, item.DayOfWeek, item.PeriodNumber }).IsUnique();
            entity.HasIndex(item => new { item.SchoolId, item.TeacherId, item.DayOfWeek, item.PeriodNumber }).IsUnique();
            entity.HasIndex(item => new { item.SchoolId, item.Room, item.DayOfWeek, item.PeriodNumber }).IsUnique();
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany().HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Class).WithMany(classroom => classroom.TimetableSlots)
                .HasForeignKey(item => item.ClassId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Teacher).WithMany().HasForeignKey(item => item.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Assessment>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(80);
            entity.Property(item => item.Subject).HasMaxLength(60);
            entity.Property(item => item.Term).HasMaxLength(24);
            entity.Property(item => item.MaximumScore).HasPrecision(8, 2);
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(item => new { item.SchoolId, item.ClassId, item.Term, item.Subject, item.Name }).IsUnique();
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany().HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Class).WithMany(classroom => classroom.Assessments)
                .HasForeignKey(item => item.ClassId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AssessmentResult>(entity =>
        {
            entity.Property(item => item.Score).HasPrecision(8, 2);
            entity.Property(item => item.Remarks).HasMaxLength(500);
            entity.HasIndex(item => new { item.SchoolId, item.AssessmentId, item.StudentId }).IsUnique();
            entity.HasQueryFilter(item => item.SchoolId == tenant.SchoolId);
            entity.HasOne(item => item.School).WithMany().HasForeignKey(item => item.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Assessment).WithMany(assessment => assessment.Results)
                .HasForeignKey(item => item.AssessmentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Student).WithMany().HasForeignKey(item => item.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FeeRecord>(entity =>
        {
            entity.Property(fee => fee.Description).HasMaxLength(80);
            entity.Property(fee => fee.Amount).HasPrecision(10, 2);
            entity.Property(fee => fee.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasQueryFilter(fee => fee.SchoolId == tenant.SchoolId);
            entity.HasOne(fee => fee.School).WithMany().HasForeignKey(fee => fee.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(fee => fee.Student)
                .WithMany(student => student.Fees)
                .HasForeignKey(fee => fee.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Grade>(entity =>
        {
            entity.Property(grade => grade.Subject).HasMaxLength(40);
            entity.Property(grade => grade.Term).HasMaxLength(20);
            entity.Property(grade => grade.Score).HasPrecision(5, 2);
            entity.HasIndex(grade => new { grade.SchoolId, grade.StudentId, grade.Subject, grade.Term }).IsUnique();
            entity.HasQueryFilter(grade => grade.SchoolId == tenant.SchoolId);
            entity.HasOne(grade => grade.School).WithMany().HasForeignKey(grade => grade.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(grade => grade.Student)
                .WithMany(student => student.Grades)
                .HasForeignKey(grade => grade.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private void ApplyTenantScope()
    {
        if (tenant.SchoolId is not int schoolId) return;

        foreach (var entry in ChangeTracker.Entries<ISchoolOwned>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.SchoolId != 0 && entry.Entity.SchoolId != schoolId)
                    throw new InvalidOperationException("A record cannot be created for another school.");
                entry.Entity.SchoolId = schoolId;
            }
            else if ((entry.State is EntityState.Modified or EntityState.Deleted) && entry.Entity.SchoolId != schoolId)
            {
                throw new InvalidOperationException("A record cannot be changed for another school.");
            }
        }
    }
}
