using System.Text.RegularExpressions;
using CodeViva.Api.Models;

namespace CodeViva.Api.Services;

// Offline mock AI service so the demo works reliably without an external API key.
public class MockAiService : IAiService
{
    public Task<AiAnalysisResult> AnalyzeCodeAsync(
        string title,
        string code,
        CancellationToken cancellationToken = default)
    {
        var lines = code.Replace("\r\n", "\n").Split('\n');
        var risks = new List<RiskItem>();

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string line = lines[i];

            if (Regex.IsMatch(line, @"(SELECT|INSERT|UPDATE|DELETE)\b", RegexOptions.IgnoreCase) &&
                (line.Contains('+') || line.Contains("$\"") || line.Contains("$@\"")))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "High",
                    Category = "SQL Injection",
                    Explanation = "Possible SQL injection from building SQL strings with concatenation or interpolation. Use parameterized queries."
                });
            }

            if (Regex.IsMatch(line, @"(password|secret|apikey|api_key)\s*=\s*""[^""]+""", RegexOptions.IgnoreCase))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "High",
                    Category = "Hardcoded Secret",
                    Explanation = "Possible hardcoded secret or password in source code. Move secrets to user secrets or environment variables."
                });
            }

            if (Regex.IsMatch(line, @"catch\s*(\([^)]*\))?\s*\{\s*\}") ||
                (line.Contains("catch", StringComparison.OrdinalIgnoreCase) &&
                 i + 1 < lines.Length && lines[i + 1].Trim() == "{}"))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "Medium",
                    Category = "Error Handling",
                    Explanation = "Empty catch block hides errors and makes debugging harder."
                });
            }

            if (line.Contains(".Result", StringComparison.Ordinal) ||
                line.Contains(".Wait(", StringComparison.Ordinal))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "Medium",
                    Category = "Async Blocking",
                    Explanation = "Blocking on an async task (.Result or .Wait) can cause deadlocks. Prefer await."
                });
            }

            if (line.Contains("Process.Start", StringComparison.Ordinal) ||
                line.Contains("eval(", StringComparison.OrdinalIgnoreCase))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "High",
                    Category = "Command Execution",
                    Explanation = "Executing external commands or dynamic code can be dangerous if inputs are untrusted."
                });
            }

            if ((line.Contains(".Trim(", StringComparison.Ordinal) ||
                 line.Contains(".ToUpper(", StringComparison.Ordinal) ||
                 line.Contains(".Customer.Name", StringComparison.Ordinal)) &&
                !code.Contains("null", StringComparison.OrdinalIgnoreCase) &&
                !code.Contains("IsNullOr", StringComparison.Ordinal))
            {
                risks.Add(new RiskItem
                {
                    Line = lineNumber,
                    Severity = "Medium",
                    Category = "Null Handling",
                    Explanation = "Possible NullReferenceException if the input or nested property is null."
                });
            }
        }

        // Keep questions tailored to the submitted snippet.
        var questions = new List<string>
        {
            $"In '{title}', what is the main purpose of this code and what inputs/outputs does it expect?",
            risks.Count > 0
                ? $"Look at line {risks[0].Line}: why could that line cause a problem, and how would you fix it?"
                : "What edge case (such as null, empty, or unexpected input) could break this code?",
            "How would you test this snippet to prove it works safely?"
        };

        return Task.FromResult(new AiAnalysisResult(risks, questions));
    }

    public Task<List<AnswerScoreResult>> ScoreAnswersAsync(
        string title,
        string code,
        List<QuestionItem> questionsWithAnswers,
        CancellationToken cancellationToken = default)
    {
        var results = new List<AnswerScoreResult>();

        foreach (var item in questionsWithAnswers)
        {
            string answer = (item.Answer ?? string.Empty).Trim();
            int wordCount = answer.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

            if (string.IsNullOrWhiteSpace(answer) ||
                answer.Equals("idk", StringComparison.OrdinalIgnoreCase) ||
                answer.Equals("na", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new AnswerScoreResult(1, "Answer does not explain the code behavior."));
            }
            else if (wordCount < 4)
            {
                results.Add(new AnswerScoreResult(4, "Too brief; add more detail about how the code works."));
            }
            else if (wordCount < 8)
            {
                results.Add(new AnswerScoreResult(7, "Good core explanation, though edge cases could be clearer."));
            }
            else
            {
                results.Add(new AnswerScoreResult(9, "Clear, detailed explanation that shows understanding of the code."));
            }
        }

        return Task.FromResult(results);
    }
}

