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
    private readonly ILogger<SubmissionsController> _logger;

    public SubmissionsController(
        AppDbContext db,
        IAiService ai,
        ILogger<SubmissionsController> logger)
    {
        _db = db;
        _ai = ai;
        _logger = logger;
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

    // POST /api/submissions/{id}/answers - Submit 3 answers, score 0-10 with reasons, compute BLOCK/PASS/REVIEW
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

        if (request.Answers.Any(string.IsNullOrWhiteSpace))
        {
            return BadRequest(new { error = "All 3 answers must be non-empty." });
        }

        var risks = DeserializeList<RiskItem>(submission.RisksJson);
        var questions = DeserializeList<QuestionItem>(submission.QuestionsJson);

        if (questions.Count != 3)
        {
            return BadRequest(new { error = "Submission does not have 3 valid questions to answer." });
        }

        for (int i = 0; i < 3; i++)
        {
            questions[i].Answer = request.Answers[i].Trim();
        }

        try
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
                questions[i].Score = Math.Clamp(scoreResults[i].Score, 0, 10);
                questions[i].Reason = scoreResults[i].Reason;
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

    private static SubmissionDetailDto ToDetailDto(Submission s) => new()
    {
        Id = s.Id,
        Title = s.Title,
        Code = s.Code,
        Risks = DeserializeList<RiskItem>(s.RisksJson),
        Questions = DeserializeList<QuestionItem>(s.QuestionsJson),
        Score = s.Score,
        Result = s.Result,
        ErrorMessage = s.ErrorMessage,
        CreatedAt = s.CreatedAt
    };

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
