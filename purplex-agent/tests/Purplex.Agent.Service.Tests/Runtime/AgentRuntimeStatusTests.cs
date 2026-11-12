using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Tests.Runtime;

/// <summary>상태 구현 계약(BR-63, BR-64): <c>new AgentRuntimeStatus(ApplyTracker tracker, RuntimeCounters counters, TimeProvider clock)</c>.</summary>
public sealed class AgentRuntimeStatusTests
{
    private readonly ManualTimeProvider _clock = new();

    private ApplyTracker NewTracker() =>
        new(new FakeApplyEffects(), new ListAgentLog(), new ApplyTrackerOptions { Reasons = new StatusReasons(new ListAgentLog()), Clock = _clock });

    // Scenario: LDAP-002/S-64 처리 수와 차단 수를 BR-63대로 센다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-64")]
    public void Current_AfterCountsAreRecorded_ReportsProcessedAndBlocked()
    {
        var counters = new RuntimeCounters();
        counters.RecordGeneral(blocked: false);
        counters.RecordGeneral(blocked: true);

        var attachment = new AgentRuntimeStatus(NewTracker(), counters, _clock).Current();

        Assert.Equal(2, attachment.ProcessedCount);
        Assert.Equal(1, attachment.BlockedCount);
    }

    // Scenario: LDAP-002/S-64 처리 수와 차단 수를 BR-63대로 센다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-64")]
    public void Current_PendingDocumentOnly_ReportsPendingRuleCount()
    {
        var tracker = NewTracker();
        tracker.Publish(new HookDocument("DOC"u8.ToArray(), "d1", "r1", 7), ApplyOrigin.Startup);

        var attachment = new AgentRuntimeStatus(tracker, new RuntimeCounters(), _clock).Current();

        Assert.Equal(7, attachment.RuleCount);
    }
}
