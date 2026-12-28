using System.Text;
using System.Text.Json;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 최근 이벤트 파일 한 줄(LDAP-001 BR-89, PIPE-001 4.5절). 키는 8개다.
/// Windows 이벤트 로그의 LDAP 차단 항목 본문도 같은 줄을 쓴다(BR-63).
/// </summary>
public static class RecentEventLine
{
    public static string Of(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var entry = item.Source;
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("timestamp", entry.Timestamp);
            writer.WriteString("operation", entry.Operation);
            writer.WriteString("sourceIp", entry.SourceIp);
            writer.WriteString("user", entry.User);
            writer.WriteString("action", entry.Action);
            writer.WriteString("dn", entry.Dn);
            writer.WriteString("filter", entry.Filter);
            writer.WriteString("matchedRuleName", entry.MatchedRuleName);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
