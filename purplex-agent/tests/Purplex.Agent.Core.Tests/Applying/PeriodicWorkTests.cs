using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 주기 처리(BR-62)의 계약: <c>new PeriodicWork(IReadOnlyList&lt;PeriodicItem&gt; items, IAgentLog log).RunOnce()</c>가 항목을 차례로 부르고,
/// 항목에서 예외가 나면 오류 로그를 남기고 다음 항목을 계속한다. <c>PeriodicItem(string Name, Action Run)</c>.
/// </summary>
public sealed class PeriodicWorkTests
{
    // Scenario: LDAP-002/S-63 주기 처리의 한 항목이 예외여도 다음 항목을 계속한다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-63")]
    public void RunOnce_TimeoutCheckThrows_LogsAndStillRunsLaterItems()
    {
        var log = new ListAgentLog();
        var called = new List<string>();
        var items = new[]
        {
            Item("버퍼 처리", called),
            new PeriodicItem("시간 초과 확인", () => throw new InvalidOperationException("흉내")),
            Item("규칙 변경", called),
            Item("최근 이벤트 쓰기", called),
            Item("표시 확인", called),
        };

        new PeriodicWork(items, log).RunOnce();

        Assert.Equal(["주기 처리 중 오류가 났습니다 (시간 초과 확인): InvalidOperationException"], log.Errors);
        Assert.Equal(["버퍼 처리", "규칙 변경", "최근 이벤트 쓰기", "표시 확인"], called);
    }

    private static PeriodicItem Item(string name, List<string> called) => new(name, () => called.Add(name));
}
