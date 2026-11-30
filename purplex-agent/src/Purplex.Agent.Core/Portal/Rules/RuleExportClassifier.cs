using System.Globalization;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>시도 결과를 BR-38 표로 나눈다. 판정만 하고 기다림·반복은 부른 쪽이 한다.</summary>
public static class RuleExportClassifier
{
    public const string TimeoutCause = "시간 초과 (10000ms)";

    public static RuleExportVerdict Classify(RuleExportAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        return attempt.Kind switch
        {
            RuleAttemptKind.TimedOut => new RuleExportVerdict(RuleExportNext.Retry, TimeoutCause),
            RuleAttemptKind.Failed => new RuleExportVerdict(RuleExportNext.Retry, PortalFailureText.Describe(attempt.Failure!)),
            _ => ClassifyHttp(attempt),
        };
    }

    private static RuleExportVerdict ClassifyHttp(RuleExportAttempt attempt)
    {
        if (attempt.StatusCode is < 200 or > 299)
        {
            return new RuleExportVerdict(RuleExportNext.Retry, $"HTTP {attempt.StatusCode.ToString(CultureInfo.InvariantCulture)}");
        }

        if (attempt.BodyLength == 0)
        {
            return new RuleExportVerdict(RuleExportNext.NoRules, string.Empty);
        }

        return IsJson(attempt.ContentType)
            ? new RuleExportVerdict(RuleExportNext.Succeeded, string.Empty)
            : new RuleExportVerdict(RuleExportNext.UseDisk, $"응답이 JSON이 아님 (Content-Type {attempt.ContentType ?? "없음"})");
    }

    private static bool IsJson(string? contentType)
    {
        var mediaType = contentType?.Split(';')[0].Trim();
        return string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase);
    }
}
