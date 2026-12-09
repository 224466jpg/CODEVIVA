using System.ComponentModel.DataAnnotations;

namespace CodeViva.Api.Models;

// Single SQLite table storing each C# code submission, its AI risks, viva Q&A, and any reviewer override.
public class Submission
{
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(10000)]
    public string Code { get; set; } = string.Empty;

    public string RisksJson { get; set; } = "[]";
    public string QuestionsJson { get; set; } = "[]";

    public double? Score { get; set; }

    [Required]
    [MaxLength(20)]
    public string Result { get; set; } = "PENDING";

    [MaxLength(500)]
    public string? ErrorMessage { get; set; }

    // Human override fields (null unless overridden by a reviewer)
    [MaxLength(20)]
    public string? OriginalResult { get; set; }

    [MaxLength(500)]
    public string? OverrideReason { get; set; }

    public DateTime? OverriddenAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class RiskItem
{
    public int Line { get; set; }
    public string Severity { get; set; } = "Low"; // Low, Medium, High
    public string Category { get; set; } = "General";
    public string Explanation { get; set; } = string.Empty;
}

public class QuestionItem
{
    public string Question { get; set; } = string.Empty;
    public string? Answer { get; set; }
    public int? Score { get; set; }
    public string? Reason { get; set; }
}

public class CreateSubmissionRequest
{
    [Required(ErrorMessage = "Title is required.")]
    [StringLength(150, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 150 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Code is required.")]
    [StringLength(10000, MinimumLength = 1, ErrorMessage = "Code must be between 1 and 10,000 characters.")]
    public string Code { get; set; } = string.Empty;
}

public class SubmitAnswersRequest
{
    [Required(ErrorMessage = "Answers are required.")]
    [MinLength(3, ErrorMessage = "Please provide all 3 answers.")]
    [MaxLength(3, ErrorMessage = "Exactly 3 answers are expected.")]
    public List<string> Answers { get; set; } = new();

    public bool TimedOut { get; set; }
}

public class OverrideSubmissionRequest
{
    [Required(ErrorMessage = "New result is required.")]
    public string NewResult { get; set; } = string.Empty;

    [Required(ErrorMessage = "A reason is required to override a result.")]
    [StringLength(500, MinimumLength = 3, ErrorMessage = "Reason must be between 3 and 500 characters.")]
    public string Reason { get; set; } = string.Empty;
}

public class VerifyReviewerRequest
{
    [Required(ErrorMessage = "Reviewer code is required.")]
    public string Code { get; set; } = string.Empty;
}

public class SubmissionSummaryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public double? Score { get; set; }
    public string Result { get; set; } = "PENDING";
    public string? OriginalResult { get; set; }
    public string? OverrideReason { get; set; }
    public DateTime? OverriddenAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SubmissionDetailDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public List<RiskItem> Risks { get; set; } = new();
    public List<QuestionItem> Questions { get; set; } = new();
    public double? Score { get; set; }
    public string Result { get; set; } = "PENDING";
    public string? ErrorMessage { get; set; }
    public string? OriginalResult { get; set; }
    public string? OverrideReason { get; set; }
    public DateTime? OverriddenAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TimeLimitSeconds { get; set; }
    public DateTime VivaExpiresAt { get; set; }
}

public class DashboardDto
{
    public int TotalSubmissions { get; set; }
    public int PassCount { get; set; }
    public int ReviewCount { get; set; }
    public int BlockCount { get; set; }
    public double? AverageScore { get; set; }
    public List<RiskCategoryCountDto> TopRiskCategories { get; set; } = new();
}

public class RiskCategoryCountDto
{
    public string Category { get; set; } = string.Empty;
    public int Count { get; set; }
}
