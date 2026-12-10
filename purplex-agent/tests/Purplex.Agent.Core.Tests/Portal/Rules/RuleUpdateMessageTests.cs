using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>조회 응답의 message: ruleUpdated가 false인 이유를 대기와 오류로 나눈다(PORTAL-002 BR-48).</summary>
public sealed class RuleUpdateMessageTests
{
    private static NotInjectedItem Item(string reason) => new()
    {
        Protection = "ldap",
        Reason = reason,
        ProcessName = "lsass.exe",
        Attempts = 1,
        Detail = "d",
        OccurredAt = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero),
    };

    // Scenario: PORTAL-002/S-67 ruleUpdated가 false면 message가 대기와 오류를 구분한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-67")]
    [InlineData(true, null, null, null, "")]
    [InlineData(false, null, null, null, "waiting: DLL의 적용 보고를 기다립니다")]
    [InlineData(false, NotAppliedReasons.Waiting, null, null, "waiting: d")]
    [InlineData(false, NotAppliedReasons.Waiting, null, "old", "waiting: d")]
    [InlineData(false, NotAppliedReasons.Rejected, null, null, "error: d")]
    [InlineData(false, NotAppliedReasons.NoResponse, null, null, "error: d")]
    [InlineData(false, null, null, "apply", "error: apply")]
    [InlineData(false, NotAppliedReasons.Waiting, "filter", null, "error: filter")]
    public void Pulled_State_WritesMessage(bool updated, string? itemReason, string? filterFailure, string? applyFailure, string expected)
    {
        var input = new RulePullInput(PortalRuleSamples.Utf8("{}"), DateTimeOffset.UnixEpoch, new RuleSummary(RuleKind.LdapRuleSet, null, 0), updated)
        {
            NotInjected = itemReason is null ? [] : [Item(itemReason)],
            FilterFailure = filterFailure,
            ApplyFailure = applyFailure,
        };

        using var payload = JsonDocument.Parse(RuleResponses.Pulled(input).Payload);

        Assert.Equal(expected, payload.RootElement.GetProperty("message").GetString());
    }
}
