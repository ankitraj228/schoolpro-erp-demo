using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Contracts;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/assessments")]
public class AssessmentsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AssessmentDto>>> List(int? classId, string? term, CancellationToken ct)
    {
        var query = db.Assessments.AsNoTracking();
        if (Access.Role(User) == "Teacher")
            query = query.Where(item => item.Class.TeacherId == Access.Id(User));
        else if (Access.Role(User) == "Parent")
        {
            var children = Access.Students(db, User).Select(student => student.Id);
            query = query.Where(item => item.Status == AssessmentStatus.Published &&
                db.Students.Any(student => student.ClassId == item.ClassId && children.Contains(student.Id)));
        }
        if (classId is > 0) query = query.Where(item => item.ClassId == classId);
        if (!string.IsNullOrWhiteSpace(term)) query = query.Where(item => item.Term == term.Trim());

        return await query.OrderByDescending(item => item.Date).ThenBy(item => item.Subject)
            .Take(200).Select(Map).ToListAsync(ct);
    }

    [Authorize(Roles = "Admin,Teacher")]
    [HttpPost]
    public async Task<ActionResult<AssessmentDto>> Create(CreateAssessmentRequest request, CancellationToken ct)
    {
        var invalid = await ValidateClassAndAssessment(request.ClassId, request.Name, request.Subject, request.Term, request.MaximumScore, ct);
        if (invalid is not null) return invalid;
        var assessment = new Assessment
        {
            SchoolId = Access.SchoolId(User), ClassId = request.ClassId,
            Name = request.Name.Trim(), Subject = request.Subject.Trim(), Term = request.Term.Trim(),
            Date = request.Date, MaximumScore = request.MaximumScore
        };
        db.Assessments.Add(assessment);
        await db.SaveChangesAsync(ct);
        return Created($"/api/assessments/{assessment.Id}", await Project(assessment.Id, ct));
    }

    [Authorize(Roles = "Admin,Teacher")]
    [HttpGet("{id:int}/results")]
    public async Task<ActionResult<List<AssessmentResultDto>>> Results(int id, CancellationToken ct)
    {
        var assessment = await AccessibleAssessments().FirstOrDefaultAsync(item => item.Id == id, ct);
        if (assessment is null) return NotFound(new { message = "Assessment not found or you cannot access it." });

        return await db.Students.AsNoTracking().Where(student => student.ClassId == assessment.ClassId)
            .OrderBy(student => student.RollNumber)
            .Select(student => new AssessmentResultDto(
                student.Id, student.FullName, student.RollNumber,
                db.AssessmentResults.Any(result => result.AssessmentId == id && result.StudentId == student.Id),
                db.AssessmentResults.Where(result => result.AssessmentId == id && result.StudentId == student.Id)
                    .Select(result => (decimal?)result.Score).FirstOrDefault() ?? 0,
                db.AssessmentResults.Where(result => result.AssessmentId == id && result.StudentId == student.Id)
                    .Select(result => result.Remarks).FirstOrDefault()))
            .ToListAsync(ct);
    }

    [Authorize(Roles = "Admin,Teacher")]
    [HttpPut("{id:int}/results")]
    public async Task<IActionResult> SaveResults(int id, SaveAssessmentResultsRequest request, CancellationToken ct)
    {
        var assessment = await AccessibleAssessments().FirstOrDefaultAsync(item => item.Id == id, ct);
        if (assessment is null) return NotFound(new { message = "Assessment not found or you cannot access it." });
        if (assessment.Status == AssessmentStatus.Published)
            return Conflict(new { message = "Published results are locked. Ask an admin to unpublish the assessment before editing." });
        if (request.Results is null || request.Results.Count == 0 || request.Results.Count > 100)
            return BadRequest(new { message = "Submit between 1 and 100 student results." });
        if (request.Results.Select(item => item.StudentId).Distinct().Count() != request.Results.Count)
            return BadRequest(new { message = "A student can appear only once in the results." });
        if (request.Results.Any(item => item.Score < 0 || item.Score > assessment.MaximumScore || item.Remarks?.Length > 500))
            return BadRequest(new { message = $"Scores must be between 0 and {assessment.MaximumScore}; remarks can be at most 500 characters." });

        var studentIds = request.Results.Select(item => item.StudentId).ToArray();
        var validIds = await db.Students.Where(student => student.ClassId == assessment.ClassId && studentIds.Contains(student.Id))
            .Select(student => student.Id).ToListAsync(ct);
        if (validIds.Count != studentIds.Length)
            return BadRequest(new { message = "Every student must belong to the assessment class." });

        var existing = await db.AssessmentResults.Where(item => item.AssessmentId == id && studentIds.Contains(item.StudentId)).ToListAsync(ct);
        foreach (var item in request.Results)
        {
            var result = existing.FirstOrDefault(row => row.StudentId == item.StudentId);
            if (result is null)
            {
                db.AssessmentResults.Add(new AssessmentResult
                {
                    SchoolId = assessment.SchoolId, AssessmentId = id, StudentId = item.StudentId,
                    Score = item.Score, Remarks = CleanRemarks(item.Remarks), RecordedById = Access.Id(User)
                });
            }
            else
            {
                result.Score = item.Score;
                result.Remarks = CleanRemarks(item.Remarks);
                result.RecordedById = Access.Id(User);
            }
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/publish")]
    public async Task<ActionResult<AssessmentDto>> Publish(int id, CancellationToken ct)
    {
        var assessment = await db.Assessments.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (assessment is null) return NotFound(new { message = "Assessment not found." });
        var studentCount = await db.Students.CountAsync(student => student.ClassId == assessment.ClassId, ct);
        var currentRoster = db.Students.Where(student => student.ClassId == assessment.ClassId).Select(student => student.Id);
        var resultCount = await db.AssessmentResults.CountAsync(result =>
            result.AssessmentId == id && currentRoster.Contains(result.StudentId), ct);
        if (studentCount == 0 || resultCount != studentCount)
            return Conflict(new { message = "Enter a result for every student in the class before publishing." });
        assessment.Status = AssessmentStatus.Published;
        await db.SaveChangesAsync(ct);
        return await Project(id, ct);
    }

    private IQueryable<Assessment> AccessibleAssessments() => Access.Role(User) == "Admin"
        ? db.Assessments
        : db.Assessments.Where(item => item.Class.TeacherId == Access.Id(User));

    private async Task<ActionResult?> ValidateClassAndAssessment(int classId, string name, string subject, string term, decimal max, CancellationToken ct)
    {
        if (name.Trim().Length is < 2 or > 80 || subject.Trim().Length is < 2 or > 60 ||
            term.Trim().Length is < 2 or > 24 || max <= 0 || max > 100000)
            return BadRequest(new { message = "Provide a name, subject, term, and a maximum score greater than zero." });
        var classroom = await db.Classes.FirstOrDefaultAsync(item => item.Id == classId, ct);
        if (classroom is null) return BadRequest(new { message = "Choose a class in this school." });
        if (Access.Role(User) == "Teacher" && classroom.TeacherId != Access.Id(User))
            return Forbid();
        return null;
    }

    private Task<AssessmentDto> Project(int id, CancellationToken ct) =>
        db.Assessments.AsNoTracking().Where(item => item.Id == id).Select(Map).FirstAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Assessment, AssessmentDto>> Map = item =>
        new AssessmentDto(item.Id, item.ClassId, item.Class.Name, item.Class.Section,
            item.Name, item.Subject, item.Term, item.Date, item.MaximumScore, item.Status, item.Results.Count);

    private static string? CleanRemarks(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

[Authorize]
[ApiController]
[Route("api/report-cards")]
public class ReportCardsController(AppDbContext db) : ControllerBase
{
    [HttpGet("{studentId:int}")]
    public async Task<ActionResult<StudentReportCardDto>> Get(int studentId, string? term, CancellationToken ct)
    {
        var student = await Access.Students(db, User).Where(item => item.Id == studentId)
            .Select(item => new StudentDto(item.Id, item.FullName, item.RollNumber, item.ClassId,
                item.Class.Name + "-" + item.Class.Section, item.ParentId, item.Parent.FullName))
            .FirstOrDefaultAsync(ct);
        if (student is null) return NotFound(new { message = "Student not found or you cannot access this student." });

        var query = db.AssessmentResults.AsNoTracking()
            .Where(result => result.StudentId == studentId && result.Assessment.Status == AssessmentStatus.Published);
        if (!string.IsNullOrWhiteSpace(term)) query = query.Where(result => result.Assessment.Term == term.Trim());
        var results = await query.OrderBy(result => result.Assessment.Term).ThenBy(result => result.Assessment.Subject)
            .Select(result => new ReportCardItemDto(
                result.AssessmentId, result.Assessment.Name, result.Assessment.Subject, result.Assessment.Term,
                result.Assessment.Date, result.Score, result.Assessment.MaximumScore,
                Math.Round(result.Score / result.Assessment.MaximumScore * 100m, 2), result.Remarks))
            .ToListAsync(ct);
        var selectedTerm = term?.Trim() ?? results.FirstOrDefault()?.Term ?? "";
        var termResults = string.IsNullOrEmpty(term) ? results : results.Where(item => item.Term == selectedTerm).ToList();
        var average = termResults.Count == 0 ? 0 : Math.Round(termResults.Average(item => item.Percentage), 2);
        return new StudentReportCardDto(student, selectedTerm, results, average);
    }
}
