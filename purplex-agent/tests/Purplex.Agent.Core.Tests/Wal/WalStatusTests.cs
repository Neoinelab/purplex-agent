using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>못 보낸 수에 따른 상태 사유(PIPE-001 BR-35~BR-37).</summary>
public sealed class WalStatusTests
{
    private static string Reason(long pending) => $"agent-fail: unconsumed WAL records {pending} exceed 10000";

    // Scenario: PIPE-001/S-35 못 보낸 수가 기준을 넘으면 사유를 켜고, 이하가 되면 끈다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-35")]
    [InlineData(10000, 0, null)]
    [InlineData(10001, 0, "agent-fail: unconsumed WAL records 10001 exceed 10000")]
    [InlineData(6000, 4001, "agent-fail: unconsumed WAL records 10001 exceed 10000")]
    [InlineData(6000, 4000, null)]
    public void Update_PendingAgainstThreshold_SetsOrClearsReason(long ldap, long rpc, string? expected)
    {
        var reasons = new StatusReasons(new ListAgentLog());
        var backlog = new WalBacklogReason(new WalBacklogSetup(10000, new ManualTimeProvider()), reasons);

        backlog.Update(ldap, rpc);

        Assert.Equal(expected, reasons.Get(StatusReasonSlot.WalBacklog));
    }

    // Scenario: PIPE-001/S-36 사유가 켜진 동안 숫자는 60초에 한 번까지만 바뀐다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-36")]
    public void Update_WhileOn_RefreshesNumberAtMostOncePerMinute()
    {
        var clock = new ManualTimeProvider();
        var reasons = new StatusReasons(new ListAgentLog());
        var backlog = new WalBacklogReason(new WalBacklogSetup(10000, clock), reasons);
        var seen = new List<string?>();

        backlog.Update(10001, 0);
        foreach (var (at, pending) in new[] { (1000, 10500L), (30000, 11000L), (59999, 11000L), (60000, 12000L), (61000, 9000L) })
        {
            clock.SetUtcNow(new DateTimeOffset(2026, 11, 5, 0, 0, 0, TimeSpan.Zero).AddMilliseconds(at));
            backlog.Update(pending, 0);
            seen.Add(reasons.Get(StatusReasonSlot.WalBacklog));
        }

        Assert.Equal([Reason(10001), Reason(10001), Reason(10001), Reason(12000), null], seen);
    }
}
