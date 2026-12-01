using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Integration.Tests.Health;

/// <summary>실제 Windows 프로세스 목록으로 LSASS 검사를 한다(HEALTH-001 BR-8, BR-54). 읽기만 하고 LSASS를 열지 않는다.</summary>
public sealed class LsassCheckIntegrationTests
{
    // Scenario: HEALTH-001/S-15 실제 프로세스 목록에서 lsass.exe를 찾는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-15")]
    public async Task RunAsync_RealProcessList_FindsLsassWithoutWarning()
    {
        var log = new ListAgentLog();
        var reasons = new StatusReasons(log);
        var round = new HealthCheckRound(
            new HealthRoundInputs { Processes = new WindowsProcessInfoPort(), Port445 = new FakePortProbe(), IsService = true },
            new HealthRoundOutputs(new ScriptedHealthComposer(), new RecordingStatusFile(), new HealthMetricsBoard()),
            new HealthRoundReporting(reasons, log, TimeProvider.System));

        await round.RunAsync(CancellationToken.None);

        Assert.Null(reasons.Get(StatusReasonSlot.LsassMissing));
        Assert.DoesNotContain(log.Warnings, line => line.StartsWith("상태 검사를 하지 못했습니다", StringComparison.Ordinal));
    }
}
