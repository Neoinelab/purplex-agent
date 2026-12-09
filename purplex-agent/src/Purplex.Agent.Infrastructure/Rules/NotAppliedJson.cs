using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>적용 이력 파일의 <c>notApplied</c> 객체와 <see cref="NotAppliedRecord"/>를 서로 바꾼다(PORTAL-004 4.3절).</summary>
internal static class NotAppliedJson
{
    private const string Malformed = "notApplied 형식이 다름";
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private static IReadOnlyList<string> Fields { get; } = ["reason", "processId", "attempts", "detail", "occurredAt", "sequence", "documentHash"];

    public static JsonElement ToElement(NotAppliedRecord record)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("reason", record.Reason);
            if (record.ProcessId is { } processId)
            {
                writer.WriteNumber("processId", processId);
            }
            else
            {
                writer.WriteNull("processId");
            }

            writer.WriteNumber("attempts", record.Attempts);
            writer.WriteString("detail", record.Detail);
            writer.WriteString("occurredAt", record.OccurredAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture));
            writer.WriteNumber("sequence", record.Sequence);
            writer.WriteString("documentHash", record.DocumentHash);
            writer.WriteEndObject();
        }

        using var parsed = JsonDocument.Parse(stream.ToArray());
        return parsed.RootElement.Clone();
    }

    /// <summary>읽지 못하면 기록 대신 경고에 적을 원인을 돌려준다.</summary>
    public static (NotAppliedRecord? Record, string? Cause) Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, Malformed);
        }

        var missing = Fields.FirstOrDefault(name => !element.TryGetProperty(name, out _));
        if (missing is not null)
        {
            return (null, $"{missing} 없음");
        }

        try
        {
            return (Parse(element), null);
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormatException)
        {
            return (null, Malformed);
        }
    }

    private static NotAppliedRecord Parse(JsonElement element)
    {
        var processId = element.GetProperty("processId");
        var reason = Text(element, "reason");
        return new NotAppliedRecord
        {
            Reason = reason is NotAppliedReasons.Rejected or NotAppliedReasons.NoResponse ? reason : throw new FormatException(),
            ProcessId = processId.ValueKind == JsonValueKind.Null ? null : processId.GetInt64(),
            Attempts = element.GetProperty("attempts").GetInt32(),
            Detail = Text(element, "detail"),
            OccurredAt = DateTimeOffset.ParseExact(
                Text(element, "occurredAt"), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
            Sequence = element.GetProperty("sequence").GetUInt64(),
            DocumentHash = Text(element, "documentHash"),
        };
    }

    private static string Text(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new FormatException();
}
