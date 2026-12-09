using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>상태 사유 자리 19개와 순서(HEALTH-001 BR-1, PORTAL-004 BR-10).</summary>
public sealed class StatusReasonsOrderTests
{
    // 스펙 BR-1 표의 순서를 시험 쪽에 따로 적는다. 제품의 열거 순서를 베끼면 순서가 틀려도 잡지 못한다.
    private static readonly StatusReasonSlot[] SpecOrder =
    [
        StatusReasonSlot.LsassMissing,
        StatusReasonSlot.Port445,
        StatusReasonSlot.Injection,
        StatusReasonSlot.RulesFileInvalid,
        StatusReasonSlot.RulesNotApplied,
        StatusReasonSlot.RulesApplyWarning,
        StatusReasonSlot.RpcRulesFileInvalid,
        StatusReasonSlot.RpcRulesNotApplied,
        StatusReasonSlot.PlatformFilters,
        StatusReasonSlot.LdapCollector,
        StatusReasonSlot.RpcCollector,
        StatusReasonSlot.PortalConnection,
        StatusReasonSlot.LdapQueueFailure,
        StatusReasonSlot.RpcQueueFailure,
        StatusReasonSlot.WalBacklog,
        StatusReasonSlot.LdapQueueFull,
        StatusReasonSlot.RpcQueueFull,
        StatusReasonSlot.RpcInjectionStatusUnknown,
        StatusReasonSlot.RpcNotInjected,
    ];

    // Scenario: HEALTH-001/S-01 자리 19개에 사유를 거꾸로 넣어도 PRD 순서로 이어 붙는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-01")]
    public void Current_NineteenReasonsSetInReverse_ListsThemInSpecOrder()
    {
        var reasons = new StatusReasons(new ListAgentLog());

        for (var index = SpecOrder.Length - 1; index >= 0; index--)
        {
            reasons.Set(SpecOrder[index], $"R{index + 1:00}");
        }

        Assert.Equal([.. Enumerable.Range(1, 19).Select(number => $"R{number:00}")], reasons.Current);
    }

    // Scenario: HEALTH-001/S-01 자리 19개에 사유를 거꾸로 넣어도 PRD 순서로 이어 붙는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-01")]
    public void Slots_AllValues_AreExactlyTheNineteenSpecSlotsInOrder()
    {
        var values = Enum.GetValues<StatusReasonSlot>().Order().ToArray();

        Assert.Equal(SpecOrder, values);
    }

    // Scenario: PORTAL-004/S-11 자리 19개에 사유를 거꾸로 넣어도 경고 자리는 5번과 6번 사이에 놓인다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-11")]
    public void Current_AllSlotsSetInReverse_PutsApplyWarningBetweenLdapApplyAndRpcRulesFile()
    {
        const string NotApplied = "LDAP rules not applied by hook: x";
        const string Warning = "LDAP rule config not updated: waiting";
        const string RpcFile = "RPC rules file invalid: y";
        var reasons = new StatusReasons(new ListAgentLog());
        var slots = Enum.GetValues<StatusReasonSlot>().Order().ToArray();

        for (var index = slots.Length - 1; index >= 0; index--)
        {
            var text = slots[index] switch
            {
                StatusReasonSlot.RulesNotApplied => NotApplied,
                StatusReasonSlot.RulesApplyWarning => Warning,
                StatusReasonSlot.RpcRulesFileInvalid => RpcFile,
                _ => $"R{index}",
            };
            reasons.Set(slots[index], text);
        }

        var current = reasons.Current.ToList();
        Assert.Equal(19, current.Count);
        Assert.Equal([NotApplied, Warning, RpcFile], current.Skip(current.IndexOf(NotApplied)).Take(3));
    }
}
