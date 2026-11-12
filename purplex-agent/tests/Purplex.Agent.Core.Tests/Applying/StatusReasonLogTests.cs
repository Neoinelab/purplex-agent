using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 상태 사유가 바뀔 때만 로그를 남긴다(LDAP-002 BR-99). Phase 7 전까지 운영자가 사유를 보는 곳은 로그뿐이다.
/// 계약: <c>StatusReasons</c>는 생성자에서 <c>IAgentLog</c>를 받는다.
/// </summary>
public sealed class StatusReasonLogTests
{
    // before: 비어 있으면 null. after: null이면 지우기, 아니면 그 글자로 켜기.
    public static TheoryData<string?, string?, string[], string[]> Changes => new()
    {
        { null, "A", ["상태 사유: A"], [] },
        { "A", "A", [], [] },
        { "A", "B", ["상태 사유: B"], [] },
        { "A", null, [], ["상태 사유 해제: A"] },
        { null, null, [], [] },
    };

    // Scenario: LDAP-002/S-78 상태 사유를 켜고 바꾸고 지울 때 바뀐 때만 로그가 남는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-78")]
    [MemberData(nameof(Changes))]
    public void SetOrClear_LogsOnlyWhenTheSlotChanges(string? before, string? after, string[] warnings, string[] infos)
    {
        var log = new ListAgentLog();
        var reasons = new StatusReasons(log);
        if (before is not null)
        {
            reasons.Set(StatusReasonSlot.Injection, before);
        }

        var warningsBefore = log.Warnings.Count;
        var infosBefore = log.Infos.Count;

        if (after is null)
        {
            reasons.Clear(StatusReasonSlot.Injection);
        }
        else
        {
            reasons.Set(StatusReasonSlot.Injection, after);
        }

        Assert.Equal(warnings, log.Warnings.Skip(warningsBefore));
        Assert.Equal(infos, log.Infos.Skip(infosBefore));
        Assert.Equal(after, reasons.Get(StatusReasonSlot.Injection));
    }

    // Scenario: LDAP-002/S-78 상태 사유를 켜고 바꾸고 지울 때 바뀐 때만 로그가 남는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-78")]
    public void Set_SameTextInAnotherSlot_LogsBecauseEachSlotIsSeparate()
    {
        var log = new ListAgentLog();
        var reasons = new StatusReasons(log);
        reasons.Set(StatusReasonSlot.Injection, "A");

        reasons.Set(StatusReasonSlot.RpcNotInjected, "A");

        Assert.Equal(["상태 사유: A", "상태 사유: A"], log.Warnings);
    }
}
