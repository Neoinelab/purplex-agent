using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>보강 값이 실리는 곳과 실리지 않는 곳(PIPE-001 BR-55, 4.5절).</summary>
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

    // Scenario: PIPE-001/S-51 보강 값은 최근 이벤트 파일 줄 끝에 붙고 Collector 메시지는 그대로다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-51")]
    public void Of_EnrichedDelete_AppendsTypeAndChildCountAtEnd()
    {
        var plain = Delete();
        var enriched = plain with { Directory = new DirectoryDetails("organizationalUnit", 3) };

        var line = RecentEventLine.Of(enriched);

        Assert.Equal(CurrentLine(plain.Source)[..^1] + ",\"objectType\":\"organizationalUnit\",\"childCount\":3}", line);
        Assert.Equal("OU 삭제 차단", JsonDocument.Parse(line).RootElement.GetProperty("matchedRuleName").GetString());
        Assert.Equal(CurrentLine(plain.Source), RecentEventLine.Of(plain));
    }

    // Scenario: PIPE-001/S-51 보강 값은 최근 이벤트 파일 줄 끝에 붙고 Collector 메시지는 그대로다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-51")]
    public void Build_EnrichedDelete_CollectorFieldsUnchangedAndWalCarriesValue()
    {
        var plain = Delete();
        var enriched = plain with { Directory = new DirectoryDetails("organizationalUnit", 3) };
        var builder = new CollectorMessageBuilder(CollectorOutputMode.Enriched, CollectorSamples.AgentIp);

        var withValue = CollectorMessageText.AllValues(builder.Build(enriched), "LdapEvent");
        var withoutValue = CollectorMessageText.AllValues(builder.Build(plain), "LdapEvent");
        var document = JsonDocument.Parse(WalDocument.Write(enriched)).RootElement;

        Assert.Equal(withoutValue, withValue);
        Assert.Equal("{\"objectType\":\"organizationalUnit\",\"childCount\":3}", document.GetProperty("ad").GetRawText());
    }
}
