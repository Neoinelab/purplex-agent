using System.Text;
using System.Text.Json;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 최근 이벤트 파일 한 줄(LDAP-001 BR-89, PIPE-001 4.5절). 보강 값이 없으면 키 8개로 지금 줄과 바이트가 같다.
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
            if (item.Directory is { } details)
            {
                writer.WriteString("objectType", details.ObjectType);
                if (details.ChildCount is { } children)
                {
                    writer.WriteNumber("childCount", children);
                }
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
