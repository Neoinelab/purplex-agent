using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>최근 이벤트 파일 한 줄의 키 8개(PIPE-001 BR-55, 4.5절).</summary>
public sealed class RecentEventLineTests
{
    private static NormalizedEvent Delete() => EventNormalizer.Normalize(
        new LdapEventEntry
        {
            Operation = "delete",
            SourceIp = "10.0.0.5",
            User = "CORP\\alice",
            Dn = "OU=Sales,DC=corp,DC=example",
            Action = "Blocked",
            MatchedRuleName = "OU 삭제 차단",
            Timestamp = 1700000000123,
        },
        "DC01") with
    { MessageId = Support.WalSamples.MessageId };

    /// <summary>LDAP-001 BR-89의 지금 줄(키 8개, Utf8JsonWriter 기본 글자 처리). PIPE-001 전의 줄을 시험이 따로 만든다.</summary>
    private static string CurrentLine(LdapEventEntry entry)
    {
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

    // Scenario: PIPE-001/S-51 예전 WAL 문서의 AD 값은 버리고 이벤트는 그대로 읽는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-51")]
    public void Of_EventFromOldDocumentWithDirectoryValue_HasEightKeys()
    {
        var old = Encoding.UTF8.GetBytes(ContractSamples.ReadText("event-wal/ldap-add-allowed-ad.wal.json"));
        var item = WalDocument.Read(old, EventOrigin.Ldap).Event!;

        Assert.Equal(CurrentLine(item.Source), RecentEventLine.Of(item));
    }

    // Scenario: PIPE-001/S-51 예전 WAL 문서의 AD 값은 버리고 이벤트는 그대로 읽는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-51")]
    public void Of_BlockedDelete_HasEightKeysAndReadableRuleName()
    {
        var item = Delete();

        var line = RecentEventLine.Of(item);

        Assert.Equal(CurrentLine(item.Source), line);
        Assert.Equal("OU 삭제 차단", JsonDocument.Parse(line).RootElement.GetProperty("matchedRuleName").GetString());
    }
}
