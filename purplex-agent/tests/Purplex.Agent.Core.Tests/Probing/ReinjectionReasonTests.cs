using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 확정 공백 사유에 시도 수를 덧붙인다(PORTAL-004 BR-49).
/// 계약(Core.Probing): <c>ProbeOutcomeRecorder.Attempts</c>(<c>RpcAttemptLedger?</c>)가 있으면 사유를 만들 때 읽는다.
/// </summary>
public sealed class ReinjectionReasonTests
{
    // Scenario: PORTAL-004/S-38 확정 공백 사유는 시도 수를 덧붙이고 다시 시도를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-38")]
    public async Task Record_ConfirmedGapWithAttempts_AppendsAttemptCountOnlyForAttemptedProcess()
    {
        await using var rig = new ProbeRig();
        var ledger = new RpcAttemptLedger();
        var spooler = new RpcProcess("spoolsv.exe", 1234);
        for (var number = 0; number < 2; number++)
        {
            ledger.Record(new RpcAttemptEnd(spooler, 1, rig.Clock.GetUtcNow()) { Result = AttemptResult.Failure(AttemptSteps.OpenTarget, 5) });
        }

        var recorder = new ProbeOutcomeRecorder(rig.Reasons, rig.Tracker, rig.Clock) { Attempts = ledger };
        var scan = ScanResult.Success(
        [
            new ClassifiedProcess(ProcessClass.Missing, spooler) { CreationTime = 1 },
            new ClassifiedProcess(ProcessClass.Missing, new RpcProcess("svchost.exe", 2200)) { CreationTime = 1 },
        ]);

        recorder.Record(scan);
        recorder.Record(scan);

        Assert.Matches(@"^RPC protection not injected: spoolsv\.exe\(1234, 시도 2번, 이유: 주입 실패 \(.+\)\), svchost\.exe\(2200\)$", rig.Gap);
    }
}
