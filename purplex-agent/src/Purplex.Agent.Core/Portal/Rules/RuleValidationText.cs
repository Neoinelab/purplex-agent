using System.Globalization;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>검증 오류 목록으로 원인을 나눠 M8·M9·M10 문구를 정한다(BR-21).</summary>
internal static class RuleValidationText
{
    public static string MessageOf(IReadOnlyList<string> errors)
    {
        if (errors.Count > 0 && errors[0].StartsWith("offset ", StringComparison.Ordinal))
        {
            return "JSON 문법 오류: " + errors[0];
        }

        var kindErrors = errors.Where(IsKindError).ToList();
        if (kindErrors.Count > 0)
        {
            return "문서 종류가 맞지 않습니다: " + string.Join("; ", kindErrors);
        }

        var count = errors.Count.ToString(CultureInfo.InvariantCulture);
        return errors.Count == 1 ? "Validation failed: 1 error" : $"Validation failed: {count} errors";
    }

    private static bool IsKindError(string error) =>
        error.StartsWith("kind: ", StringComparison.Ordinal) || error.StartsWith("apiVersion: ", StringComparison.Ordinal);
}
