using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>LDAP 이벤트를 Collector로 보낼 값으로 바꾸기(COLL-001 BR-17~BR-27, BR-30, 4.4·4.5절).</summary>
public sealed class LdapMessageTests
{
    private const string Proto = "LdapEvent";

    private static readonly int[] EmptyInRaw = [1, 2, 3, 5, 31];

    private static CollectorMessage Build(NormalizedEvent item, CollectorOutputMode mode = CollectorOutputMode.Enriched) =>
        new CollectorMessageBuilder(mode, CollectorSamples.AgentIp).Build(item);

    private static LdapEventEntry Search(string operation = "search", string action = "Allowed") => new()
    {
        Operation = operation,
        Action = action,
        NativeEventId = 1,
        Timestamp = 1700000000123,
    };

    // Scenario: COLL-001/S-08 LDAP 차단 검색을 enriched로 바꾼다
    [Fact]
    [Trait("Scenario", "COLL-001/S-08")]
    public void Build_SearchBlockedEnriched_MatchesLdapSearchBlockedExample()
    {
        var item = CollectorSamples.Ldap("search-blocked");

        var message = Build(item);

        Assert.Equal(CollectorChannel.Ldap, message.Channel);
        CollectorSamples.AssertMatches("ldap-search-blocked", CollectorMessageText.Renderer(message, Proto));
    }

    // Scenario: COLL-001/S-09 raw는 시각과 DLL 값 12개만 채운다
    [Fact]
    [Trait("Scenario", "COLL-001/S-09")]
    public void Build_SearchBlockedRaw_FillsOnlyTimestampAndDllValues()
    {
        var item = CollectorSamples.Ldap("search-blocked");

        var message = Build(item, CollectorOutputMode.Raw);

        CollectorSamples.AssertMatches("ldap-search-blocked-raw", CollectorMessageText.Renderer(message, Proto));
        Assert.Equal(["", "", "", "", ""], EmptyInRaw.Select(message.Text));
        Assert.Equal(new CollectorTimestamp(1700000000, 123000000), message.Time(4));
    }

    // Scenario: COLL-001/S-10 LDAP Operation을 event_type으로 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-10")]
    [InlineData("search", "LDAP_SEARCH_CALL")]
    [InlineData("add", "LDAP_ADD_CALL")]
    [InlineData("delete", "LDAP_DELETE_CALL")]
    [InlineData("modify", "LDAP_MODIFY_CALL")]
    [InlineData("modifydn", "LDAP_MODIFYDN_CALL")]
    [InlineData("compare", "LDAP_COMPARE_CALL")]
    [InlineData("extended", "LDAP_EXTENDED_CALL")]
    [InlineData("config_updated", "CONFIG_UPDATED")]
    [InlineData("config_rejected", "CONFIG_REJECTED")]
    [InlineData("protection_added", "PROTECTION_ADDED")]
    [InlineData("protection_removed", "PROTECTION_REMOVED")]
    [InlineData("dll_counters", "DLL_COUNTERS")]
    public void Build_LdapOperation_MapsToEventType(string operation, string eventType)
    {
        var item = CollectorSamples.Normalize(Search(operation));

        var message = Build(item);

        Assert.Equal(eventType, message.Text(5));
    }

    // Scenario: COLL-001/S-12 message_id는 이벤트 하나에 한 번만 정한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-12")]
    public void Build_SameEventTwiceAndOtherEvent_KeepsOneUuidPerEvent()
    {
        var builder = new CollectorMessageBuilder(CollectorOutputMode.Enriched, CollectorSamples.AgentIp);
        var stage = new Support.StageRig();
        stage.Receive(System.Text.Encoding.UTF8.GetBytes(Contracts.ContractSamples.ReadText("ldap-event/search-blocked.jsonl")));
        stage.Receive(System.Text.Encoding.UTF8.GetBytes(Contracts.ContractSamples.ReadText("ldap-event/add-allowed.jsonl")));
        var queued = stage.Queue.Snapshot();
        var (first, second) = (queued[0], queued[1]);

        var ids = new[] { builder.Build(first).Text(1), builder.Build(first).Text(1), builder.Build(second).Text(1) };

        Assert.All(ids, id => Assert.True(CollectorSamples.IsUuidV4(id), $"UUID 버전 4가 아님: '{id}'"));
        Assert.Equal(ids[0], ids[1]);
        Assert.NotEqual(ids[0], ids[2]);
        Assert.Equal((first.MessageId, second.MessageId), (ids[0], ids[2]));
    }

    // Scenario: COLL-001/S-14 시각과 요청 값 크기를 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-14")]
    [InlineData(1700000000123L, 0L, 1700000000L, 123000000, 0)]
    [InlineData(1700000000000L, 2147483647L, 1700000000L, 0, 2147483647)]
    [InlineData(1700000000999L, 2147483648L, 1700000000L, 999000000, 2147483647)]
    public void Build_TimestampAndRequestValueSize_SplitsTimeAndCapsSize(long ms, long size, long seconds, int nanos, int sent)
    {
        var item = CollectorSamples.Normalize(Search() with { Timestamp = ms, RequestValueSize = size });

        var message = Build(item);

        Assert.Equal(new CollectorTimestamp(seconds, nanos), message.Time(4));
        Assert.Equal(sent, message.Number(21));
    }

    // Scenario: COLL-001/S-17 판정, 심각도, 맞은 규칙 이름
    [Theory]
    [Trait("Scenario", "COLL-001/S-17")]
    [InlineData("Blocked", "LAPS 차단", "block")]
    [InlineData("Allowed", "관리자 허용", "allow")]
    [InlineData("Allowed", "", "allow")]
    public void Build_LdapActionAndRuleName_SendsVerdictAndNameWithoutLevel(string action, string name, string verdict)
    {
        var item = CollectorSamples.Normalize(Search(action: action) with { MatchedRuleName = name });

        var message = Build(item);

        Assert.Equal(verdict, message.Text(19));
        Assert.Equal(name, message.Text(31));
        Assert.DoesNotContain(CollectorSamples.FieldsOf(Proto), row => row.Name == "level");
    }

    // Scenario: COLL-001/S-18 LDAP 관리 이벤트는 공통 필드만 보낸다
    [Fact]
    [Trait("Scenario", "COLL-001/S-18")]
    public void Build_ConfigUpdated_SendsCommonFieldsWithoutReportValues()
    {
        var item = CollectorSamples.Ldap("config-updated");

        var message = Build(item);

        CollectorSamples.AssertMatches("ldap-config-updated", CollectorMessageText.Renderer(message, Proto));
        var values = CollectorMessageText.AllValues(message, Proto);
        Assert.DoesNotContain(values, value => value.Contains("3d1d3adcb57f49f2", StringComparison.Ordinal));
        Assert.DoesNotContain(values, value => value.Contains("a9ee143f9e6e3aaa", StringComparison.Ordinal));
        Assert.DoesNotContain("2", values);
    }
}
