using System.Text.Json;

namespace Purplex.Agent.Core.Portal;

public sealed record PortalMessage(string MessageType, string Content);

/// <summary>읽은 메시지 또는 무시할 때 남길 경고 한 줄. 둘 중 하나만 값을 가진다.</summary>
public sealed record PortalReadResult(PortalMessage? Message, string? Warning);

/// <summary>포털이 보낸 메시지 하나를 읽는다(BR-30·BR-32). messageType 키만 대소문자까지 그대로 본다.</summary>
public static class PortalReader
{
    public static PortalReadResult Read(byte[] bytes, bool isText)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (!isText)
        {
            return Unreadable("텍스트 메시지가 아님");
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            return FromRoot(document.RootElement);
        }
        catch (JsonException)
        {
            return Unreadable("JSON이 아님");
        }
    }

    private static PortalReadResult FromRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Unreadable("JSON 객체가 아님");
        }

        if (!root.TryGetProperty("messageType", out var type))
        {
            return Unreadable("messageType 없음");
        }

        if (type.ValueKind != JsonValueKind.String)
        {
            return Unreadable("messageType이 문자열이 아님");
        }

        var content = root.TryGetProperty("data", out var data) ? data.GetRawText() : root.GetRawText();
        return new PortalReadResult(new PortalMessage(type.GetString()!, content), null);
    }

    private static PortalReadResult Unreadable(string cause) => new(null, PortalLogText.Unreadable(cause));
}
