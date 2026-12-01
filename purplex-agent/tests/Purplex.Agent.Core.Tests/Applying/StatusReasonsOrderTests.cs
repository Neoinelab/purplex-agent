using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>상태 사유 자리 18개와 순서(HEALTH-001 BR-1).</summary>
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

    // Scenario: HEALTH-001/S-01 자리 18개에 사유를 거꾸로 넣어도 PRD 순서로 이어 붙는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-01")]
    public void Current_EighteenReasonsSetInReverse_ListsThemInSpecOrder()
    {
        var reasons = new StatusReasons(new ListAgentLog());

        for (var index = SpecOrder.Length - 1; index >= 0; index--)
        {
            reasons.Set(SpecOrder[index], $"R{index + 1:00}");
        }

        Assert.Equal([.. Enumerable.Range(1, 18).Select(number => $"R{number:00}")], reasons.Current);
    }

    // Scenario: HEALTH-001/S-01 자리 18개에 사유를 거꾸로 넣어도 PRD 순서로 이어 붙는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-01")]
    public void Slots_AllValues_AreExactlyTheEighteenSpecSlotsInOrder()
    {
        var values = Enum.GetValues<StatusReasonSlot>().Order().ToArray();

        Assert.Equal(SpecOrder, values);
    }
}
