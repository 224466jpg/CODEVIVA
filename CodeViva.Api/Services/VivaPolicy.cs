using System.Security.Cryptography;
using System.Text;
using CodeViva.Api.Models;

namespace CodeViva.Api.Services;

public static class VivaPolicy
{
    public const int TimeLimitSeconds = 180; // 3 minutes
    public const int GraceSeconds = 15;      // 15 seconds of network/auto-submit grace

    private static readonly HashSet<string> AllowedOverrideResults = new(StringComparer.OrdinalIgnoreCase)
    {
        "PASS", "REVIEW", "BLOCK"
    };

    public static bool IsWithinTimeLimit(DateTime createdAtUtc, DateTime nowUtc)
    {
        TimeSpan elapsed = nowUtc - createdAtUtc;
        return elapsed <= TimeSpan.FromSeconds(TimeLimitSeconds + GraceSeconds);
    }

    public static void ApplyOverride(Submission submission, string newResult, string reason, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Override reason is required.", nameof(reason));
        }

        string normalizedResult = (newResult ?? string.Empty).Trim().ToUpperInvariant();
        if (!AllowedOverrideResults.Contains(normalizedResult))
        {
            throw new ArgumentException("Result must be PASS, REVIEW, or BLOCK.", nameof(newResult));
        }

        // Preserve the very first automated result even if overridden more than once.
        submission.OriginalResult ??= submission.Result;
        submission.Result = normalizedResult;
        submission.OverrideReason = reason.Trim();
        submission.OverriddenAt = nowUtc;
    }

    public static bool IsReviewerCodeValid(string? providedCode, string? expectedCode)
    {
        if (string.IsNullOrWhiteSpace(providedCode) || string.IsNullOrWhiteSpace(expectedCode))
        {
            return false;
        }

        byte[] providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(providedCode.Trim()));
        byte[] expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedCode.Trim()));
        return CryptographicOperations.FixedTimeEquals(providedHash, expectedHash);
    }
}

