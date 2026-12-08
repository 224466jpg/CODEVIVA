using CodeViva.Api.Models;
using CodeViva.Api.Services;
using Xunit;

namespace CodeViva.Tests;

public class ResultEvaluatorTests
{
    [Fact]
    public void Evaluate_HighSeverityRisk_AlwaysBlocksEvenWithPerfectScores()
    {
        var risks = new List<RiskItem>
        {
            new() { Line = 3, Severity = "High", Explanation = "SQL injection risk" }
        };
        var scores = new[] { 10, 10, 10 };

        var (average, result) = ResultEvaluator.Evaluate(risks, scores);

        Assert.Equal(10, average);
        Assert.Equal("BLOCK", result);
    }

    [Fact]
    public void Evaluate_AverageSevenOrMoreAndNoHighRisk_ReturnsPass()
    {
        var risks = new List<RiskItem>();
        var scores = new[] { 7, 7, 7 };

        var (average, result) = ResultEvaluator.Evaluate(risks, scores);

        Assert.Equal(7, average);
        Assert.Equal("PASS", result);
    }

    [Fact]
    public void Evaluate_AverageBelowSevenAndNoHighRisk_ReturnsReview()
    {
        var risks = new List<RiskItem>();
        var scores = new[] { 6, 7, 7 }; // average 6.67

        var (average, result) = ResultEvaluator.Evaluate(risks, scores);

        Assert.Equal(6.67, average);
        Assert.Equal("REVIEW", result);
    }

    [Fact]
    public void Evaluate_MediumAndLowRisksWithPassingScore_ReturnsPass()
    {
        var risks = new List<RiskItem>
        {
            new() { Line = 5, Severity = "Medium", Explanation = "Empty catch block" },
            new() { Line = 9, Severity = "Low", Explanation = "Missing null check" }
        };
        var scores = new[] { 8, 8, 8 };

        var (average, result) = ResultEvaluator.Evaluate(risks, scores);

        Assert.Equal(8, average);
        Assert.Equal("PASS", result);
    }

    [Fact]
    public void Evaluate_WhenAiFailed_ReturnsErrorAndNeverPasses()
    {
        var risks = new List<RiskItem>();
        var scores = new[] { 10, 10, 10 };

        var (_, result) = ResultEvaluator.Evaluate(risks, scores, aiFailed: true);

        Assert.Equal("ERROR", result);
    }

    [Fact]
    public void Evaluate_ScoresOutsideZeroToTen_AreClamped()
    {
        var risks = new List<RiskItem>();
        var scores = new[] { -5, 15, 7 }; // clamped to 0, 10, 7 -> avg 5.67

        var (average, result) = ResultEvaluator.Evaluate(risks, scores);

        Assert.Equal(5.67, average);
        Assert.Equal("REVIEW", result);
    }
}

