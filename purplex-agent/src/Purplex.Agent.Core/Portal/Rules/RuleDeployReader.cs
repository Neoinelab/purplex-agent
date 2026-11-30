using System.Text;
using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>배포 메시지 읽기 결과(BR-1·BR-2). Document가 null이면 document 키가 없거나 문자열이 아니다.</summary>
public sealed record RuleDeployRead(byte[]? Document);

public static class RuleDeployReader
{
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>message.Content(data 또는 객체 전체)에서 "document" 문자열을 UTF-8 바이트로 꺼낸다. 다른 키는 보지 않는다.</summary>
    public static RuleDeployRead Read(PortalMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        try
        {
            using var content = JsonDocument.Parse(message.Content);
            var root = content.RootElement;
            var found = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("document", out var document) && document.ValueKind == JsonValueKind.String;
            return new RuleDeployRead(found ? Utf8.GetBytes(root.GetProperty("document").GetString()!) : null);
        }
        catch (JsonException)
        {
            return new RuleDeployRead(null);
        }
    }
}
