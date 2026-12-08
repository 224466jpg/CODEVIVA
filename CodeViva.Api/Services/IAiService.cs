using CodeViva.Api.Models;

namespace CodeViva.Api.Services;

public record AiAnalysisResult(List<RiskItem> Risks, List<string> Questions);

public record AnswerScoreResult(int Score, string Reason);

public interface IAiService
{
    Task<AiAnalysisResult> AnalyzeCodeAsync(
        string title,
        string code,
        CancellationToken cancellationToken = default);

    Task<List<AnswerScoreResult>> ScoreAnswersAsync(
        string title,
        string code,
        List<QuestionItem> questionsWithAnswers,
        CancellationToken cancellationToken = default);
}

