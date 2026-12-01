using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>판정 한 번의 단계와 예외 처리, 실행 형태(HEALTH-001 BR-6, BR-10, 4.7절 H7).</summary>
public sealed class HealthCheckRoundTests
{
    private const string RoundError = "상태 판정 중 오류가 났습니다: InvalidOperationException";

    // Scenario: HEALTH-001/S-08 판정 한 단계의 예외는 오류 로그만 남기고 다음 판정을 막지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-08")]
    public async Task RunAsync_ComposeFailsThreeTimes_LogsH7AtZeroAndSixtyAndWritesOnlyAtNinety()
    {
        var rig = new HealthRoundRig();
        rig.ScriptedComposer.FailFirst = 3;
        var round = rig.Create();

        foreach (var second in new[] { 0, 30, 60, 90 })
        {
            await rig.RunAt(round, second);
        }

        Assert.Equal([RoundError, RoundError], rig.Log.Errors);
        var written = Assert.Single(rig.File.Written);
        using var document = JsonDocument.Parse(written);
        Assert.Equal("2026-12-01T08:01:30Z", document.RootElement.GetProperty("timestamp").GetString());
    }

    // Scenario: HEALTH-001/S-08 판정 한 단계의 예외는 오류 로그만 남기고 다음 판정을 막지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-08")]
    public async Task RunAsync_ComposeFails_DoesNotThrowToCaller()
    {
        var rig = new HealthRoundRig();
        rig.ScriptedComposer.FailFirst = 1;
        var round = rig.Create();

        var failure = await Record.ExceptionAsync(() => rig.RunAt(round, 0));

        Assert.Null(failure);
        Assert.Equal([RoundError], rig.Log.Errors);
    }

    // Scenario: HEALTH-001/S-14 콘솔 호스트에서는 LSASS·445 검사를 하지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-14")]
    public async Task RunAsync_ConsoleHost_SkipsBothChecksAndKeepsSlotsOff()
    {
        var rig = new HealthRoundRig();
        rig.Processes.Clear();
        rig.Port.Reachable = false;
        rig.Inputs = rig.DefaultInputs() with { IsService = false };

        await rig.RunOnceAsync();

        Assert.Equal(0, rig.Processes.StartedLists);
        Assert.Empty(rig.Port.Requests);
        Assert.Null(rig.Reason(StatusReasonSlot.LsassMissing));
        Assert.Null(rig.Reason(StatusReasonSlot.Port445));
        Assert.Single(rig.File.Written);
    }
}
