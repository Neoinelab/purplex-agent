using System.Globalization;
using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class LdapEventLineReaderTests
{
    // Scenario: LDAP-001/S-23 읽지 못한 줄은 버리고 내용을 로그에 남기지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-23")]
    [InlineData("{\"Operation\":\"search\",\"Dn\":\"PRIVATEDN\"")]
    [InlineData("{\"Operation\":\"search\",\"Dn\":\"PRIVATEDN\",\"NativeEventId\":1,\"Timestamp\":2}")]
    [InlineData("{\"Operation\":\"search\",\"Dn\":\"PRIVATEDN\",\"Action\":\"Allowed\",\"NativeEventId\":\"abc\",\"Timestamp\":2}")]
    [InlineData("{\"Operation\":\"unknown\",\"Dn\":\"PRIVATEDN\",\"Action\":\"Allowed\",\"NativeEventId\":1,\"Timestamp\":2}")]
    public void TryRead_UnreadableLine_DropsItCountsFailureAndLogsOnlyLength(string line)
    {
        var log = new ListAgentLog();
        var reader = new LdapEventLineReader(log);
        var bytes = Encoding.UTF8.GetBytes(line);

        var read = reader.TryRead(bytes, out var entry);

        Assert.False(read);
        Assert.Null(entry);
        Assert.Equal(1, reader.FailedCount);
        Assert.Contains(log.All, message => message.Contains(bytes.Length.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.DoesNotContain(log.All, message => message.Contains("PRIVATEDN", StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-23 읽지 못한 줄은 버리고 내용을 로그에 남기지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-23")]
    public void TryRead_DnWithInvalidUtf8Byte_DropsLineWithoutThrowing()
    {
        var log = new ListAgentLog();
        var reader = new LdapEventLineReader(log);
        var bytes = Encoding.UTF8.GetBytes("{\"Operation\":\"search\",\"Dn\":\"PRIVATEDN").Concat(new byte[] { 0xFF })
            .Concat(Encoding.UTF8.GetBytes("\",\"Action\":\"Allowed\",\"NativeEventId\":1,\"Timestamp\":2}")).ToArray();

        var read = false;
        LdapEventEntry? entry = null;
        var failure = Record.Exception(() => read = reader.TryRead(bytes, out entry));

        Assert.Null(failure);
        Assert.False(read);
        Assert.Null(entry);
        Assert.Equal(1, reader.FailedCount);
        Assert.DoesNotContain(log.All, message => message.Contains("PRIVATEDN", StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-23 읽지 못한 줄은 버리고 내용을 로그에 남기지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-23")]
    [InlineData("config_updated", ",\"DocumentHash\":\"00c1a2b3d4e5f607\",\"RulesetHash\":\"11d2b3c4e5f60718\",\"RuleCount\":3")]
    [InlineData("config_rejected", ",\"DocumentHash\":\"00c1a2b3d4e5f607\",\"Reason\":\"PRIVATEDN\"")]
    public void TryRead_ReportWithoutConfigSequence_DropsLineInsteadOfReadingZero(string operation, string keys)
    {
        var log = new ListAgentLog();
        var reader = new LdapEventLineReader(log);
        var line = Encoding.UTF8.GetBytes(
            $"{{\"Operation\":\"{operation}\",\"User\":\"SYSTEM\",\"Action\":\"Allowed\"{keys},\"NativeEventId\":1,\"Timestamp\":2}}");

        var read = reader.TryRead(line, out var entry);

        Assert.False(read);
        Assert.Null(entry);
        Assert.Equal(1, reader.FailedCount);
        Assert.DoesNotContain(log.All, message => message.Contains("PRIVATEDN", StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-19")]
    [InlineData("search-blocked")]
    [InlineData("add-allowed")]
    [InlineData("modifydn")]
    [InlineData("extended")]
    [InlineData("protection-added")]
    [InlineData("protection-removed")]
    [InlineData("config-updated")]
    [InlineData("config-rejected")]
    [InlineData("escape")]
    public void TryRead_ContractSampleLine_YieldsTheValuesListedInFieldsTsv(string id)
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText($"ldap-event/{id}.jsonl"));
        var fields = ContractSamples.ReadText($"ldap-event/{id}.fields.tsv").Split('\n').Select(row => row.Split('\t', 2));
        var reader = new LdapEventLineReader(new ListAgentLog());

        var read = reader.TryRead(line, out var entry);

        Assert.True(read);
        foreach (var field in fields)
        {
            Assert.Equal(Unescape(field[1]), Render(entry!, field[0]));
        }
    }

    // Scenario: COLL-001/S-01 고친 이벤트 예시를 양쪽이 같게 만들고 읽는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-01")]
    [InlineData("search-blocked")]
    [InlineData("add-allowed")]
    [InlineData("modifydn")]
    [InlineData("extended")]
    [InlineData("escape")]
    [InlineData("search-limit-exceeded")]
    public void TryRead_SampleWithoutMatchedRuleJson_YieldsFieldsTsvAndKeepsNoRuleJsonSlot(string id)
    {
        var text = ContractSamples.ReadText($"ldap-event/{id}.jsonl");
        var fields = ContractSamples.ReadText($"ldap-event/{id}.fields.tsv").Split('\n').Select(row => row.Split('\t', 2)).ToList();
        var reader = new LdapEventLineReader(new ListAgentLog());

        var read = reader.TryRead(Encoding.UTF8.GetBytes(text), out var entry);

        Assert.True(read);
        Assert.DoesNotContain("MatchedRuleJson", text, StringComparison.Ordinal);
        Assert.DoesNotContain(fields, field => field[0] == "MatchedRuleJson");
        foreach (var field in fields)
        {
            Assert.Equal(Unescape(field[1]), Render(entry!, field[0]));
        }

        Assert.Null(typeof(LdapEventEntry).GetProperty("MatchedRuleJson"));
    }

    // Scenario: COLL-001/S-04 예전 DLL이 보낸 MatchedRuleJson 키가 있는 줄도 읽는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-04")]
    public void TryRead_OldLineWithMatchedRuleJson_ReadsOtherValuesAndKeepsNoRuleJson()
    {
        const string hashKey = "\"RulesetHash\":\"a9ee143f9e6e3aaa\",";
        const string oldKey = "\"MatchedRuleJson\":\"{\\\"name\\\":\\\"x\\\"}\",";
        var original = ContractSamples.ReadText("ldap-event/search-blocked.jsonl");
        var oldLine = original.Replace(hashKey, hashKey + oldKey, StringComparison.Ordinal);
        var fields = ContractSamples.ReadText("ldap-event/search-blocked.fields.tsv").Split('\n').Select(row => row.Split('\t', 2));
        var reader = new LdapEventLineReader(new ListAgentLog());

        var read = reader.TryRead(Encoding.UTF8.GetBytes(oldLine), out var entry);

        Assert.NotEqual(original, oldLine);
        Assert.True(read);
        Assert.Equal(0, reader.FailedCount);
        foreach (var field in fields)
        {
            Assert.Equal(Unescape(field[1]), Render(entry!, field[0]));
        }

        var texts = typeof(LdapEventEntry).GetProperties()
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => (string?)property.GetValue(entry));
        Assert.DoesNotContain(texts, text => text is not null && text.Contains("\"name\"", StringComparison.Ordinal));
    }

    // fields.tsv 문자열은 역슬래시 두 개, \n, \t, \u00xx만 풀어 읽는다(contracts/README.md). 앞에서부터 한 번에 풀어 겹침을 막는다.
    private static string Unescape(string value) => System.Text.RegularExpressions.Regex.Replace(
        value,
        @"\\(\\|n|t|u[0-9a-fA-F]{4})",
        match => match.Groups[1].Value switch
        {
            "\\" => "\\",
            "n" => "\n",
            "t" => "\t",
            var code => ((char)int.Parse(code[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString(),
        });

    private static string Render(LdapEventEntry entry, string key) => key switch
    {
        "Operation" => entry.Operation,
        "SourceIp" => entry.SourceIp,
        "SourcePort" => entry.SourcePort,
        "User" => entry.User,
        "Dn" => entry.Dn,
        "Filter" => entry.Filter,
        "Scope" => entry.Scope,
        "Oid" => entry.Oid,
        "Attributes" => string.Join('|', entry.Attributes),
        "Action" => entry.Action,
        "NewDn" => entry.NewDn,
        "RequestValueSize" => entry.RequestValueSize.ToString(CultureInfo.InvariantCulture),
        "MatchedRuleName" => entry.MatchedRuleName,
        "Overrode" => entry.Overrode ? "true" : "false",
        "RulesetHash" => entry.RulesetHash,
        "ExemptedRuleIndex" => entry.ExemptedRuleIndex.ToString(CultureInfo.InvariantCulture),
        "ExemptedRuleName" => entry.ExemptedRuleName,
        "InputLimit" => entry.InputLimit,
        "ConnectionsDropped" => entry.ConnectionsDropped.ToString(CultureInfo.InvariantCulture),
        "EventsLost" => entry.EventsLost.ToString(CultureInfo.InvariantCulture),
        "OtherLost" => entry.OtherLost.ToString(CultureInfo.InvariantCulture),
        "DiagnosticsLost" => entry.DiagnosticsLost.ToString(CultureInfo.InvariantCulture),
        "FaultsCaught" => entry.FaultsCaught.ToString(CultureInfo.InvariantCulture),
        "NativeEventId" => entry.NativeEventId.ToString(CultureInfo.InvariantCulture),
        "Timestamp" => entry.Timestamp.ToString(CultureInfo.InvariantCulture),
        "ConfigSequence" => entry.ConfigSequence.ToString(CultureInfo.InvariantCulture),
        "DocumentHash" => entry.DocumentHash,
        "RuleCount" => entry.RuleCount.ToString(CultureInfo.InvariantCulture),
        "Reason" => entry.Reason,
        _ => throw new InvalidOperationException($"알 수 없는 키: {key}"),
    };
}
