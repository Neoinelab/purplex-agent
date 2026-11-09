using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Purplex.Agent.Core.Startup;

/// <summary>표시 파일 내용의 해석 결과. 손상이면 <see cref="IsCorrupt"/>이고, 아니면 연속 시작 수가 있다(BR-43).</summary>
public sealed record CrashMarkerContent(int ConsecutiveStarts, bool IsCorrupt)
{
    public static CrashMarkerContent Corrupt { get; } = new(0, true);
}

/// <summary>표시 파일 바이트의 만들기와 해석(4.1절). 해석은 바이트만 보는 순수 코드다.</summary>
public static class CrashMarkerFormat
{
    private const int SupportedSchema = 1;

    public static byte[] Serialize(int consecutiveStarts, DateTimeOffset at)
    {
        var time = at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"schemaVersion\":{SupportedSchema},\"consecutiveStarts\":{consecutiveStarts},\"lastStartAt\":\"{time}\"}}");
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>JSON이 깨졌거나 schemaVersion이 1이 아니거나 consecutiveStarts가 1 이상의 정수가 아니면 손상이다.</summary>
    public static CrashMarkerContent Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !TryInt(root, "schemaVersion", out var schema)
                || schema != SupportedSchema
                || !TryInt(root, "consecutiveStarts", out var starts)
                || starts < 1)
            {
                return CrashMarkerContent.Corrupt;
            }

            return new CrashMarkerContent(starts, false);
        }
        catch (JsonException)
        {
            return CrashMarkerContent.Corrupt;
        }
    }

    private static bool TryInt(JsonElement root, string name, out int value)
    {
        value = 0;
        return root.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }
}
