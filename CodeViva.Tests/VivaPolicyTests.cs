using CodeViva.Api.Models;
using CodeViva.Api.Services;
using Xunit;

namespace CodeViva.Tests;

public class VivaPolicyTests
{
    [Fact]
    public void IsWithinTimeLimit_WithinThreeMinutes_ReturnsTrue()
    {
        var created = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var now = created.AddSeconds(180);

        Assert.True(VivaPolicy.IsWithinTimeLimit(created, now));
    }

    [Fact]
    public void IsWithinTimeLimit_WithinGracePeriod_ReturnsTrue()
    {
        var created = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var now = created.AddSeconds(VivaPolicy.TimeLimitSeconds + VivaPolicy.GraceSeconds);

        Assert.True(VivaPolicy.IsWithinTimeLimit(created, now));
    }

    [Fact]
    public void IsWithinTimeLimit_AfterGracePeriod_ReturnsFalse()
    {
        var created = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var now = created.AddSeconds(VivaPolicy.TimeLimitSeconds + VivaPolicy.GraceSeconds + 1);

        Assert.False(VivaPolicy.IsWithinTimeLimit(created, now));
    }

    [Fact]
    public void ApplyOverride_ValidInput_StoresOriginalNewResultReasonAndTime()
    {
        var submission = new Submission { Result = "BLOCK" };
        var overrideTime = new DateTime(2026, 12, 9, 10, 5, 0, DateTimeKind.Utc);

        VivaPolicy.ApplyOverride(submission, "pass", "Verified parameterized query in PR #12", overrideTime);

        Assert.Equal("BLOCK", submission.OriginalResult);
        Assert.Equal("PASS", submission.Result);
        Assert.Equal("Verified parameterized query in PR #12", submission.OverrideReason);
        Assert.Equal(overrideTime, submission.OverriddenAt);
    }

    [Fact]
    public void ApplyOverride_SecondOverride_PreservesFirstOriginalResult()
    {
        var submission = new Submission { Result = "BLOCK" };
        var t1 = new DateTime(2026, 12, 9, 10, 5, 0, DateTimeKind.Utc);
        var t2 = t1.AddMinutes(2);

        VivaPolicy.ApplyOverride(submission, "REVIEW", "First review", t1);
        VivaPolicy.ApplyOverride(submission, "PASS", "Confirmed fix", t2);

        Assert.Equal("BLOCK", submission.OriginalResult);
        Assert.Equal("PASS", submission.Result);
        Assert.Equal("Confirmed fix", submission.OverrideReason);
        Assert.Equal(t2, submission.OverriddenAt);
    }

    [Fact]
    public void ApplyOverride_EmptyReason_ThrowsArgumentException()
    {
        var submission = new Submission { Result = "REVIEW" };

        Assert.Throws<ArgumentException>(() =>
            VivaPolicy.ApplyOverride(submission, "PASS", "   ", DateTime.UtcNow));
    }

    [Fact]
    public void ApplyOverride_InvalidResult_ThrowsArgumentException()
    {
        var submission = new Submission { Result = "REVIEW" };

        Assert.Throws<ArgumentException>(() =>
            VivaPolicy.ApplyOverride(submission, "PENDING", "Valid reason", DateTime.UtcNow));
    }

    [Theory]
    [InlineData("secret-123", "secret-123", true)]
    [InlineData(" secret-123 ", "secret-123", true)]
    [InlineData("wrong-code", "secret-123", false)]
    [InlineData("", "secret-123", false)]
    [InlineData("secret-123", "", false)]
    [InlineData("secret-123", null, false)]
    public void IsReviewerCodeValid_ChecksConfigurationSafely(
        string? provided,
        string? expected,
        bool expectedValid)
    {
        Assert.Equal(expectedValid, VivaPolicy.IsReviewerCodeValid(provided, expected));
    }
}

