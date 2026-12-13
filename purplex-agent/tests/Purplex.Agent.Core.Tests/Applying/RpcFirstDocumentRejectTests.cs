using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>RPC DLL이 첫 문서를 거부할 때 오는 두 보고를 에이전트가 처리하는 방식(RPC-003 BR-77).</summary>
public sealed class RpcFirstDocumentRejectTests
{
    private const string Hash3 = "00c1a2b3d4e5f607";
    private const string RejectReason = "문서 해시가 머리말과 다릅니다";

    // Scenario: RPC-003/S-65 첫 문서 거부의 해제와 거부 보고를 차례로 받으면 그 프로세스는 거부 집합에 남는다
    [Fact]
    [Trait("Scenario", "RPC-003/S-65")]
    public void HandleReport_RemovedThenRejected_KeepsProcessRejectedAndRecordsRelease()
    {
        var reasons = new StatusReasons(new ListAgentLog());
        var attempts = new RpcAttemptLedger();
        var tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = reasons, Log = new ListAgentLog(), Attempts = attempts });
        var document = new RpcPublishedDocument(3, Hash3, 2);
        var spooler = new RpcProcess("spoolsv.exe", 1234);
        tracker.DocumentWritten(document);

        tracker.HandleReport(RpcEvents.Removed(spooler, RejectReason));
        tracker.HandleReport(RpcEvents.Rejected(spooler, document, RejectReason));

        Assert.Equal([spooler], tracker.Rejected);
        Assert.Empty(tracker.Applied);
        Assert.Equal(
            $"RPC rules not applied by hook: DLL이 거부함 (일련번호 3, 해시 {Hash3}, 프로세스 spoolsv.exe(1234)): {RejectReason}",
            reasons.Get(StatusReasonSlot.RpcRulesNotApplied));
        var recorded = Assert.Single(attempts.Snapshot.Recorded);
        Assert.Equal(spooler, recorded.Process);
        Assert.Equal(RejectReason, recorded.ReleaseReason);
    }
}
