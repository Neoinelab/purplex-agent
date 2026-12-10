using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// 조회 응답의 <c>notInjectedReason</c> 형식과 <c>ruleUpdated</c>(PORTAL-004 BR-20~BR-23), 바뀐 M15(BR-17).
/// 계약(Core.Portal.Rules): <c>NotInjectedItem</c>, <c>RulePullInput.NotInjected</c>, <c>RuleResponses.DllNoResponse(writes, waitSeconds, notes)</c>.
/// </summary>
public sealed class NotInjectedPayloadTests
{
    private static readonly PortalIdentity Identity = new("DC01", "10.0.70.5", "2026-11-19T01:02:03Z");

    private static void AssertSameBytes(string fixtureName, string messageType, RuleResponse response) =>
        Assert.Equal(
            PortalSamples.Utf8(PortalSamples.Fixture(fixtureName)),
            PortalSamples.Utf8(PortalMessages.Response(Identity, messageType, response.Payload)));

    private static NotInjectedItem Item(string protection, string reason, long? processId) => new()
    {
        Protection = protection,
        Reason = reason,
        ProcessId = processId,
        ProcessName = processId is null ? null : "svc.exe",
        Attempts = 1,
        Detail = "d",
        OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero),
    };

    private static RulePullInput LdapPull(bool ruleUpdated) => new(
        PortalSamples.Utf8(PortalSamples.Fixture("rule-export-ldap.portal.json")),
        new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero),
        new RuleSummary(RuleKind.LdapRuleSet, "2026.11.02-1", 1) { UpdatedAt = new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero) },
        ruleUpdated);

    private static RulePullInput RpcPull(bool ruleUpdated) => new(
        PortalSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}"""),
        new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.Zero),
        new RuleSummary(RuleKind.RpcRuleSet, null, 0),
        ruleUpdated);

    // Scenario: PORTAL-004/S-15 응답 없음 배포 응답의 바이트가 계약 예시와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-15")]
    public void DllNoResponse_FourWritesFortySeconds_EqualsFixtureBytes() =>
        AssertSameBytes("ldap-config-push-noresponse.agent.json", "ldap_config_push", RuleResponses.DllNoResponse(4, 40, []));

    // Scenario: PORTAL-004/S-18 조회 응답의 바이트가 계약 예시와 같다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-18")]
    [InlineData("ldap-config-pull.agent.json")]
    [InlineData("rpc-config-pull-noversion.agent.json")]
    [InlineData("ldap-config-pull-rejected.agent.json")]
    [InlineData("rpc-config-pull-items.agent.json")]
    public void Pulled_ExampleItems_EqualsFixtureBytes(string fixtureName)
    {
        var rejected = new NotInjectedItem
        {
            Protection = "ldap",
            Reason = "rejected",
            ProcessId = 712,
            ProcessName = "lsass.exe",
            Attempts = 1,
            Detail = "LDAP DLL이 규칙을 거부했습니다 (일련번호 8, 해시 00c1a2b3d4e5f607): rule parse failed",
            OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 1, 900, TimeSpan.Zero),
        };
        var channel = new NotInjectedItem
        {
            Protection = "rpc",
            Reason = "waiting",
            Attempts = 0,
            Detail = "규칙 통로가 준비되지 않았습니다",
            OccurredAt = new DateTimeOffset(2026, 12, 8, 8, 59, 0, TimeSpan.Zero),
        };
        var failed = new NotInjectedItem
        {
            Protection = "rpc",
            Reason = "fail",
            ProcessId = 1234,
            ProcessName = "spoolsv.exe",
            Attempts = 3,
            Detail = "주입 실패 (단계 대상 열기, 오류 5)",
            OccurredAt = new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.FromHours(9)),
        };
        var (messageType, input) = fixtureName switch
        {
            "ldap-config-pull.agent.json" => ("ldap_config_pull", LdapPull(true)),
            "rpc-config-pull-noversion.agent.json" => ("rpc_config_pull", RpcPull(false)),
            "ldap-config-pull-rejected.agent.json" => ("ldap_config_pull", LdapPull(true) with { NotInjected = [rejected] }),
            _ => ("rpc_config_pull", RpcPull(true) with { NotInjected = [failed, channel] }),
        };

        AssertSameBytes(fixtureName, messageType, RuleResponses.Pulled(input));
    }

    // Scenario: PORTAL-004/S-19 항목은 정렬하고 100개까지 담고 DLL 글자를 다듬는다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-19")]
    public void Pulled_TwoHundredTwoItemsInReverse_SortsLimitsAndTidiesDllText()
    {
        var log = new ListAgentLog();
        var tracker = new RpcApplyTracker(new RpcApplyTrackerOptions
        {
            Reasons = new StatusReasons(log),
            Log = log,
            Clock = new ManualTimeProvider(),
        });
        var document = new RpcPublishedDocument(9, "0123456789abcdef", 1);
        tracker.DocumentWritten(document);
        for (var processId = 5000; processId >= 4800; processId--)
        {
            var reason = processId == 4800 ? "a\nb" + new string('x', 297) : "bad";
            tracker.HandleReport(Support.RpcEvents.Rejected(new RpcProcess("svc.exe", processId), document, reason));
        }

        var items = RpcNotAppliedItems.Build(new RpcNotAppliedFacts
        {
            Apply = tracker.Snapshot,
            ChannelNotReadySince = new DateTimeOffset(2026, 12, 8, 8, 59, 0, TimeSpan.Zero),
        });
        var response = RuleResponses.Pulled(RpcPull(true) with { NotInjected = [.. items.Reverse()] });

        using var payload = JsonDocument.Parse(response.Payload);
        var written = payload.RootElement.GetProperty("notInjectedReason").EnumerateArray().ToArray();
        Assert.Equal(100, written.Length);
        Assert.Equal(JsonValueKind.Null, written[0].GetProperty("processId").ValueKind);
        Assert.Equal(Enumerable.Range(4800, 99), written.Skip(1).Select(item => item.GetProperty("processId").GetInt32()));
        const string Head = "DLL이 거부함 (일련번호 9, 해시 0123456789abcdef): ";
        var detail = written[1].GetProperty("detail").GetString()!;
        Assert.StartsWith(Head + "a\\u000Ab", detail, StringComparison.Ordinal);
        Assert.Equal(257, detail.Length - Head.Length);
        Assert.EndsWith("…", detail, StringComparison.Ordinal);
        Assert.All(written, item => Assert.Equal(
            ["protection", "reason", "processId", "processName", "attempts", "detail", "occurredAt"],
            item.EnumerateObject().Select(property => property.Name)));
        Assert.All(written, item => Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", item.GetProperty("occurredAt").GetString()));
    }

    // Scenario: PORTAL-004/S-20 ruleUpdated는 지금 조건과 항목 없음이 모두 맞을 때만 참이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-20")]
    [InlineData("ldap", true, 0, true)]
    [InlineData("ldap", true, 1, false)]
    [InlineData("ldap", false, 0, false)]
    [InlineData("rpc", true, 0, true)]
    [InlineData("rpc", true, 150, false)]
    [InlineData("rpc", false, 0, false)]
    public void Pulled_ConditionAndItemCount_DecidesRuleUpdated(string kind, bool condition, int count, bool expected)
    {
        var items = Enumerable.Range(1, count).Select(number => Item(kind, "waiting", number)).ToList();
        var input = (kind == "ldap" ? LdapPull(condition) : RpcPull(condition)) with { NotInjected = items };

        var response = RuleResponses.Pulled(input);

        using var payload = JsonDocument.Parse(response.Payload);
        Assert.Equal(expected, payload.RootElement.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal(expected, response.Pull!.RuleUpdated);
        Assert.Equal(Math.Min(count, 100), payload.RootElement.GetProperty("notInjectedReason").GetArrayLength());
    }

    // Scenario: PORTAL-004/S-20 ruleUpdated는 지금 조건과 항목 없음이 모두 맞을 때만 참이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-20")]
    public void PullInvalid_WithItems_CarriesThemAfterFalseRuleUpdated()
    {
        var response = RuleResponses.PullInvalid(RpcPull(true) with { NotInjected = [Item("rpc", "waiting", 7)] }, 1);

        using var payload = JsonDocument.Parse(response.Payload);
        Assert.Equal(
            ["header", "document", "version", "updatedAt", "ruleUpdated", "message", "notInjectedReason"],
            payload.RootElement.EnumerateObject().Select(property => property.Name));
        Assert.False(payload.RootElement.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal(1, payload.RootElement.GetProperty("notInjectedReason").GetArrayLength());
    }
}
