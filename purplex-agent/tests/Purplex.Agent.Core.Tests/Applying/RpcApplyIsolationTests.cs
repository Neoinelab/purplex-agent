using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>RPC 적용 보고가 LDAP 적용 이력과 LDAP 적용 추적에 영향을 주지 않는지(RPC-001 BR-59·BR-60).</summary>
public sealed class RpcApplyIsolationTests
{
    private static readonly RpcPublishedDocument Doc7 = new(7, "00c1a2b3d4e5f607", 2);
    private static readonly RpcProcess Lsass = new("lsass.exe", 712);
    private static readonly RpcProcess Spooler = new("spoolsv.exe", 2048);

    // Scenario: RPC-001/S-53 RPC 적용 보고는 rule-apply-history.json에 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-53")]
    public void Receive_UpdatedAndRejectedReports_WriteNoApplyHistory()
    {
        using var folder = new TempFolder();
        var flow = new RpcFlow(new EventMemoryQueue(1000));
        flow.Tracker.DocumentWritten(Doc7);

        flow.Receive(RpcEvents.ManagementLine("config_updated", Lsass, Doc7), 712);
        flow.Receive(RpcEvents.ManagementLine("config_rejected", Spooler, Doc7), 2048);

        Assert.Equal([Lsass], flow.Tracker.Applied);
        Assert.Equal([Spooler], flow.Tracker.Rejected);
        Assert.Empty(Directory.GetFileSystemEntries(folder.Root));
    }

    // Scenario: RPC-001/S-54 RPC 보고와 LDAP 보고는 서로의 적용 추적에 전달되지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-54")]
    public void Receive_SameSequenceOnBothPipes_EachReportReachesOnlyItsOwnTracker()
    {
        var queue = new EventMemoryQueue(1000);
        var rpc = new RpcFlow(queue);
        var ldapRig = new TrackerRig(firstSequence: 7);
        ldapRig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);
        var ldap = new LdapFlow(queue, rpc.Clock, ldapRig.Tracker);
        rpc.Tracker.DocumentWritten(Doc7);

        rpc.Receive(RpcEvents.ManagementLine("config_rejected", Spooler, Doc7), 2048);

        Assert.Equal(7UL, ldapRig.Tracker.Pending!.Sequence);
        Assert.Equal(0, ldapRig.Effects.RestoreCalls);
        Assert.Null(ldapRig.Reason);
        ldap.Receive(LdapEvents.ManagementLine("config_updated", 7, Documents.A.DocumentHash, Documents.A.RulesetHash, Documents.A.RuleCount));
        Assert.Equal([Spooler], rpc.Tracker.Rejected);
        Assert.Empty(rpc.Tracker.Applied);
        Assert.Equal(Documents.A, ldapRig.Tracker.LastApplied);
    }
}
