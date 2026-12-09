using System.Text.Json;
using CodeViva.Api.Data;
using CodeViva.Api.Models;
using CodeViva.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CodeViva.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SubmissionsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IAiService _ai;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SubmissionsController> _logger;

    public SubmissionsController(
        AppDbContext db,
        IAiService ai,
        IConfiguration configuration,
        ILogger<SubmissionsController> logger)
    {
        _db = db;
        _ai = ai;
        _configuration = configuration;
        _logger = logger;
    }

    // GET /api/submissions/dashboard - Real counts, average score, and top risk categories
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> GetDashboard(CancellationToken cancellationToken)
    {
        var submissions = await _db.Submissions
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var scored = submissions.Where(s => s.Score.HasValue).Select(s => s.Score!.Value).ToList();
        var categoryCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var submission in submissions)
        {
            foreach (var risk in DeserializeList<RiskItem>(submission.RisksJson))
            {
                string category = ResolveCategory(risk);
                categoryCounts[category] = categoryCounts.GetValueOrDefault(category) + 1;
            }
        }

        var topCategories = categoryCounts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Take(5)
            .Select(kv => new RiskCategoryCountDto { Category = kv.Key, Count = kv.Value })
            .ToList();

        return Ok(new DashboardDto
        {
            TotalSubmissions = submissions.Count,
            PassCount = submissions.Count(s => s.Result == "PASS"),
            ReviewCount = submissions.Count(s => s.Result == "REVIEW"),
            BlockCount = submissions.Count(s => s.Result == "BLOCK"),
            AverageScore = scored.Count > 0 ? Math.Round(scored.Average(), 2) : null,
            TopRiskCategories = topCategories
        });
    }

    // GET /api/submissions - List all submissions for History
    [HttpGet]
    public async Task<ActionResult<List<SubmissionSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var items = await _db.Submissions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SubmissionSummaryDto
            {
                Id = s.Id,
                Title = s.Title,
                Score = s.Score,
                Result = s.Result,
                OriginalResult = s.OriginalResult,
                OverrideReason = s.OverrideReason,
                OverriddenAt = s.OverriddenAt,
                CreatedAt = s.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    // GET /api/submissions/{id} - Get one submission for Viva screen
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SubmissionDetailDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var submission = await _db.Submissions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (submission is null)
        {
            return NotFound(new { error = $"Submission {id} was not found." });
        }

        return Ok(ToDetailDto(submission));
    }

    // POST /api/submissions - Submit code, find risks, and generate 3 questions
    [HttpPost]
    [EnableRateLimiting("ai-endpoints")]
    public async Task<ActionResult<SubmissionDetailDto>> Create(
        [FromBody] CreateSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new { error = "Title and Code cannot be empty or whitespace." });
        }

        // Store submitted code as plain text only (never execute it).
        var submission = new Submission
        {
            Title = request.Title.Trim(),
            Code = request.Code,
            Score = null,
            Result = "PENDING",
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            var analysis = await _ai.AnalyzeCodeAsync(submission.Title, submission.Code, cancellationToken);

            var questions = analysis.Questions
                .Take(3)
                .Select(q => new QuestionItem { Question = q })
                .ToList();

            submission.RisksJson = JsonSerializer.Serialize(analysis.Risks, JsonOptions);
            submission.QuestionsJson = JsonSerializer.Serialize(questions, JsonOptions);
            submission.ErrorMessage = null;

            _db.Submissions.Add(submission);
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Created submission {SubmissionId}: RiskCount={RiskCount}, QuestionCount={QuestionCount}, Result={Result}",
                submission.Id, analysis.Risks.Count, questions.Count, submission.Result);

            return CreatedAtAction(nameof(GetById), new { id = submission.Id }, ToDetailDto(submission));
        }
        catch (AiServiceException ex)
        {
            _logger.LogWarning("AI code analysis failed for new submission: {Reason}", ex.Message);

            submission.Result = "ERROR";
            submission.ErrorMessage = ex.Message;

            _db.Submissions.Add(submission);
            await _db.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status502BadGateway, ToDetailDto(submission));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI code analysis failed for new submission.");

            submission.Result = "ERROR";
            submission.ErrorMessage = "AI analysis failed. Please check your AI settings or switch to Mock mode and try again.";

            _db.Submissions.Add(submission);
            await _db.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status502BadGateway, ToDetailDto(submission));
        }
    }

    // POST /api/submissions/{id}/answers - Submit 3 answers within time limit, score 0-10, compute BLOCK/PASS/REVIEW
    [HttpPost("{id:int}/answers")]
    [EnableRateLimiting("ai-endpoints")]
    public async Task<ActionResult<SubmissionDetailDto>> SubmitAnswers(
        int id,
        [FromBody] SubmitAnswersRequest request,
        CancellationToken cancellationToken)
    {
        var submission = await _db.Submissions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (submission is null)
        {
            return NotFound(new { error = $"Submission {id} was not found." });
        }

        if (!VivaPolicy.IsWithinTimeLimit(submission.CreatedAt, DateTime.UtcNow))
        {
            return BadRequest(new
            {
                error = "Viva time limit (3 minutes) has expired. Answers cannot be accepted after the deadline."
            });
        }

        if (!request.TimedOut && request.Answers.Any(string.IsNullOrWhiteSpace))
        {
            return BadRequest(new { error = "All 3 answers must be non-empty." });
        }

        var risks = DeserializeList<RiskItem>(submission.RisksJson);
        var questions = DeserializeList<QuestionItem>(submission.QuestionsJson);

        if (questions.Count != 3)
        {
            return BadRequest(new { error = "Submission does not have 3 valid questions to answer." });
        }

        var blankIndexes = new HashSet<int>();
        for (int i = 0; i < 3; i++)
        {
            string trimmed = (request.Answers[i] ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                blankIndexes.Add(i);
                questions[i].Answer = "(No answer submitted before time expired)";
            }
            else
            {
                questions[i].Answer = trimmed;
            }
        }

        try
        {
            if (blankIndexes.Count == 3)
            {
                for (int i = 0; i < 3; i++)
                {
                    questions[i].Score = 0;
                    questions[i].Reason = "No answer submitted before time expired.";
                }
            }
            else
            {
                var scoreResults = await _ai.ScoreAnswersAsync(
                    submission.Title,
                    submission.Code,
                    questions,
                    cancellationToken);

                if (scoreResults.Count != 3)
                {
                    throw new InvalidOperationException("AI did not return 3 valid answer scores.");
                }

                for (int i = 0; i < 3; i++)
                {
                    if (blankIndexes.Contains(i))
                    {
                        questions[i].Score = 0;
                        questions[i].Reason = "No answer submitted before time expired.";
                    }
                    else
                    {
                        questions[i].Score = Math.Clamp(scoreResults[i].Score, 0, 10);
                        questions[i].Reason = scoreResults[i].Reason;
                    }
                }
            }

            var (average, result) = ResultEvaluator.Evaluate(
                risks,
                questions.Select(q => q.Score ?? 0),
                aiFailed: false);

            submission.QuestionsJson = JsonSerializer.Serialize(questions, JsonOptions);
            submission.Score = average;
            submission.Result = result;
            submission.ErrorMessage = null;

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Evaluated submission {SubmissionId}: Score={Score}, Result={Result}",
                submission.Id, submission.Score, submission.Result);

            return Ok(ToDetailDto(submission));
        }
        catch (AiServiceException ex)
        {
            _logger.LogWarning("AI scoring failed for submission {SubmissionId}: {Reason}", submission.Id, ex.Message);

            var (_, errorResult) = ResultEvaluator.Evaluate(risks, Array.Empty<int>(), aiFailed: true);
            submission.QuestionsJson = JsonSerializer.Serialize(questions, JsonOptions);
            submission.Score = null;
            submission.Result = errorResult; // Always "ERROR", never "PASS"
            submission.ErrorMessage = ex.Message;

            await _db.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status502BadGateway, ToDetailDto(submission));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI scoring failed for submission {SubmissionId}.", submission.Id);

            var (_, errorResult) = ResultEvaluator.Evaluate(risks, Array.Empty<int>(), aiFailed: true);
            submission.QuestionsJson = JsonSerializer.Serialize(questions, JsonOptions);
            submission.Score = null;
            submission.Result = errorResult; // Always "ERROR", never "PASS"
            submission.ErrorMessage = "AI scoring failed. Your submission was not passed. Please try again.";

            await _db.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status502BadGateway, ToDetailDto(submission));
        }
    }

    // POST /api/submissions/verify-reviewer - Check Reviewer:Code without exposing it
    [HttpPost("verify-reviewer")]
    public ActionResult VerifyReviewer([FromBody] VerifyReviewerRequest request)
    {
        string? expectedCode = _configuration["Reviewer:Code"];
        if (string.IsNullOrWhiteSpace(expectedCode))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "Reviewer code is not configured on the server." });
        }

        if (!VivaPolicy.IsReviewerCodeValid(request.Code, expectedCode))
        {
            return Unauthorized(new { error = "Invalid reviewer code." });
        }

        return Ok(new { valid = true });
    }

    // POST /api/submissions/{id}/override - Reviewer overrides result with a required reason
    [HttpPost("{id:int}/override")]
    public async Task<ActionResult<SubmissionDetailDto>> OverrideResult(
        int id,
        [FromBody] OverrideSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        string? expectedCode = _configuration["Reviewer:Code"];
        if (string.IsNullOrWhiteSpace(expectedCode))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "Reviewer code is not configured on the server." });
        }

        string? providedCode = Request.Headers["X-Reviewer-Code"].FirstOrDefault();
        if (!VivaPolicy.IsReviewerCodeValid(providedCode, expectedCode))
        {
            return Unauthorized(new { error = "Invalid or missing reviewer code." });
        }

        var submission = await _db.Submissions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (submission is null)
        {
            return NotFound(new { error = $"Submission {id} was not found." });
        }

        try
        {
            VivaPolicy.ApplyOverride(submission, request.NewResult, request.Reason, DateTime.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Submission {SubmissionId} overridden from {OriginalResult} to {NewResult}.",
            submission.Id, submission.OriginalResult, submission.Result);

        return Ok(ToDetailDto(submission));
    }

    private static SubmissionDetailDto ToDetailDto(Submission s)
    {
        DateTime createdUtc = DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc);
        return new SubmissionDetailDto
        {
            Id = s.Id,
            Title = s.Title,
            Code = s.Code,
            Risks = DeserializeList<RiskItem>(s.RisksJson),
            Questions = DeserializeList<QuestionItem>(s.QuestionsJson),
            Score = s.Score,
            Result = s.Result,
            ErrorMessage = s.ErrorMessage,
            OriginalResult = s.OriginalResult,
            OverrideReason = s.OverrideReason,
            OverriddenAt = s.OverriddenAt,
            CreatedAt = createdUtc,
            TimeLimitSeconds = VivaPolicy.TimeLimitSeconds,
            VivaExpiresAt = createdUtc.AddSeconds(VivaPolicy.TimeLimitSeconds)
        };
    }

    private static string ResolveCategory(RiskItem risk)
    {
        if (!string.IsNullOrWhiteSpace(risk.Category) &&
            !risk.Category.Equals("General", StringComparison.OrdinalIgnoreCase))
        {
            return risk.Category.Trim();
        }

        string text = risk.Explanation ?? string.Empty;
        if (text.Contains("SQL injection", StringComparison.OrdinalIgnoreCase)) return "SQL Injection";
        if (text.Contains("null", StringComparison.OrdinalIgnoreCase)) return "Null Handling";
        if (text.Contains("overflow", StringComparison.OrdinalIgnoreCase)) return "Overflow";
        if (text.Contains("round", StringComparison.OrdinalIgnoreCase)) return "Rounding";
        if (text.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("password", StringComparison.OrdinalIgnoreCase)) return "Hardcoded Secret";
        if (text.Contains("catch", StringComparison.OrdinalIgnoreCase)) return "Error Handling";
        return "General";
    }

    private static List<T> DeserializeList<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? new List<T>();
        }
        catch
        {
            return new List<T>();
        }
    }
}
