using System.Diagnostics;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Hosting;

/// <summary>
/// 서비스 시작·중지 함수와 시작 경로의 관계(BR-57~60). 계약: <c>AgentLifecycleService.StartAsync</c>는 시작 줄을 쓰고 시작 경로를 배경 작업으로 띄운 뒤 곧바로 돌아오고,
/// <c>StopAsync</c>는 시작 경로를 취소해 최대 10초 기다린 뒤 파이프 서버, 주기 처리, consumer를 멈춘다. 제거 신호와 표시 파일은 건드리지 않는다.
/// </summary>
public sealed class LdapLifecycleTests
{
    private const string Prefix = "DLL not injected into LSASS: ";

    // Scenario: LDAP-002/S-56 시작 함수는 주입을 기다리지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-56")]
    public async Task StartAsync_OffsetsCalculationIsSlow_ReturnsWithin100MsAndLogsStartLine()
    {
        using var rig = new ProtectionHostRig();
        using var release = new ManualResetEventSlim();
        rig.Offsets.Block = release;

        var watch = Stopwatch.StartNew();
        await rig.Lifecycle.StartAsync(CancellationToken.None);
        watch.Stop();

        Assert.True(watch.ElapsedMilliseconds < 100, $"시작 함수가 {watch.ElapsedMilliseconds}ms 걸렸습니다");
        Assert.Contains(rig.HostLog.Messages, line => line.StartsWith("에이전트를 시작합니다", StringComparison.Ordinal));
        release.Set();
        await rig.Lifecycle.StopAsync(CancellationToken.None);
    }

    // Scenario: LDAP-002/S-57 중지하면 DLL을 남기고 제거 신호를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-57")]
    public async Task StopAsync_ProtectionRunning_KeepsMarkerAndSignalAndStopsWorkers()
    {
        using var rig = new ProtectionHostRig();
        await rig.Lifecycle.StartAsync(CancellationToken.None);
        Assert.True(rig.WaitUntilCalled("주입 시도"));
        rig.Waiter.OnProtectionAdded();
        var writesBefore = rig.Marker.Writes.ToList();

        await rig.Lifecycle.StopAsync(CancellationToken.None);

        Assert.Equal(1, rig.Order.CountOf("제거 신호 끄기"));
        Assert.Equal(writesBefore, rig.Marker.Writes);
        Assert.Equal(0, rig.Marker.DeleteCalls);
        Assert.Equal(1, rig.Marker.Value);
        Assert.Equal(1, rig.Order.CountOf("파이프 서버 멈춤"));
        Assert.Equal(1, rig.Order.CountOf("주기 처리와 consumer 멈춤"));
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task StopAsync_WaitingForProtectionAdded_EndsWaitAtOnceWithoutReason()
    {
        using var rig = new ProtectionHostRig();
        await rig.Lifecycle.StartAsync(CancellationToken.None);
        Assert.True(rig.WaitUntilCalled("주입 시도"));

        var watch = Stopwatch.StartNew();
        await rig.Lifecycle.StopAsync(CancellationToken.None);
        watch.Stop();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"중지가 {watch.Elapsed.TotalSeconds}초 걸렸습니다");
        Assert.Null(rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-59 시작 경로의 예외가 서비스를 끝내지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-59")]
    public void RunAsync_PreparationStageThrows_LogsErrorSetsReasonAndDoesNotFault()
    {
        using var rig = new ProtectionHostRig();
        rig.Unload.Crash = new InvalidOperationException("준비 단계 흉내");

        var run = rig.Runner.RunAsync(CancellationToken.None);
        rig.Finish(run);

        Assert.Equal(TaskStatus.RanToCompletion, run.Status);
        Assert.Contains("LDAP 보호 시작 중 오류가 났습니다: InvalidOperationException", rig.Log.Errors);
        Assert.Equal(Prefix + "시작 경로 오류 (InvalidOperationException)", rig.InjectionReason);
    }
}
