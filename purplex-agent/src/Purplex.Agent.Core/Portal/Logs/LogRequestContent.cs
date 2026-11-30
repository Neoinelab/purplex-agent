using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>요청 내용(PortalMessage.Content)에서 필드를 읽는다. 객체가 아니면 모든 필드가 없는 것이다(BR-4).</summary>
internal static class LogRequestContent
{
    /// <summary>필드를 복제해 돌려준다. 없거나 내용이 객체가 아니면 null이다.</summary>
    public static JsonElement? Field(string content, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) ? value.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>글자 필드. 없거나 글자가 아니면 null이다.</summary>
    public static string? Text(string content, string name) =>
        Field(content, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
}
