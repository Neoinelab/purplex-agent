using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>log_runtime 요청의 줄 수(BR-18). Failure가 있으면 R4로 거부한다.</summary>
public sealed record LogRuntimeRequest(int Lines, string? Failure)
{
    public const int DefaultLines = 200;
    public const int MaxLines = 5000;

    public static LogRuntimeRequest Read(string content)
    {
        var field = LogRequestContent.Field(content, "lines");
        if (field is null)
        {
            return new LogRuntimeRequest(DefaultLines, null);
        }

        var valid = field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt32(out var lines) && lines is >= 1 and <= MaxLines;
        return valid
            ? new LogRuntimeRequest(field.Value.GetInt32(), null)
            : new LogRuntimeRequest(0, PortalLogMessages.LinesRange);
    }
}
