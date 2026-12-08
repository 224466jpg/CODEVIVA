using CodeViva.Api.Models;

namespace CodeViva.Api.Services;

public static class ResultEvaluator
{
    public static (double AverageScore, string Result) Evaluate(
        IEnumerable<RiskItem> risks,
        IEnumerable<int> scores,
        bool aiFailed = false)
    {
        var clampedScores = scores.Select(s => Math.Clamp(s, 0, 10)).ToList();
        double average = clampedScores.Count > 0
            ? Math.Round(clampedScores.Average(), 2)
            : 0;

        // Never pass if the AI call failed.
        if (aiFailed)
        {
            return (average, "ERROR");
        }

        // BLOCK if any risk has High severity.
        bool hasHighRisk = risks.Any(r =>
            string.Equals(r.Severity?.Trim(), "High", StringComparison.OrdinalIgnoreCase));

        if (hasHighRisk)
        {
            return (average, "BLOCK");
        }

        // Otherwise PASS if average is 7 or more, else REVIEW.
        string result = average >= 7.0 ? "PASS" : "REVIEW";
        return (average, result);
    }
}

