using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 서비스는 두 보호를 함께 정리하고 RPC DLL에는 손대지 않고 멈춘다(RPC-004 BR-22~BR-24). 멈춤 대기 시간은 가짜 시계로 잰다.</summary>
public sealed class RpcStopFeature
{
    // Scenario: RPC-004/S-24 공용 consumer는 두 경로의 파이프와 주기 처리를 멈춘 뒤에 멈춘다
    [Fact]
    [Trait("Scenario", "RPC-004/S-24")]
    public async Task Stop_BothPaths_ConsumerStopsAfterPipesAndPeriodicWork()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        await rig.StartAsync();
        rig.WaitForPaths();
        // When
        rig.StopAndMeasure();
        // Then
        var calls = rig.Order.Calls.ToList();
        var consumerStop = calls.IndexOf("consumer 멈춤");
        Assert.Equal(1, rig.Order.CountOf("consumer 멈춤"));
        foreach (var before in new[] { "LDAP 파이프 멈춤", "RPC 파이프 멈춤", "LDAP 주기 처리 멈춤", "RPC 주기 처리 멈춤" })
        {
            Assert.True(calls.IndexOf(before) is >= 0 and var index && index < consumerStop, $"{before}가 consumer 멈춤보다 앞이어야 합니다");
        }
    }

    // Scenario: RPC-004/S-25 두 시작 경로가 모두 막혀 있어도 멈춤은 함께 10초만 기다린다
    [Fact]
    [Trait("Scenario", "RPC-004/S-25")]
    public async Task Stop_BothPathsBlocked_WaitsTenSecondsTogetherAndWarnsForEach()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        rig.Offsets.Block = new ManualResetEventSlim(false);
        rig.RpcWatch.Block = new ManualResetEventSlim(false);
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWatch.Starts == 1 && rig.Order.CountOf("함수 위치 계산") == 1));
        // When
        var stopping = rig.BeginStop();
        Assert.True(rig.Clock.ActiveTimerCount >= 2);
        rig.Clock.Advance(TimeSpan.FromSeconds(10));
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        // Then
        Assert.True(StartPathRig.WaitUntil(() =>
            rig.Log.Warnings.Contains("RPC 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다") &&
            rig.Log.Warnings.Contains("LDAP 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다")));
        Assert.Single(rig.Log.Warnings, "RPC 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다");
        Assert.Single(rig.Log.Warnings, "LDAP 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다");
    }

    // Scenario: RPC-004/S-26 멈출 때 RPC 공유 메모리와 규칙 파일을 바꾸지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-26")]
    public async Task Stop_RpcMode_DoesNotWriteSharedMemoryOrTouchRuleFiles()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        await rig.StartAsync();
        rig.WaitForPaths();
        var writes = rig.RpcWriter.Calls;
        var rulesBefore = Snapshot(rig.RpcRulesPath);
        var backupBefore = Snapshot(rig.RpcRulesPath + ".bak");
        // When
        rig.StopAndMeasure();
        // Then
        Assert.Equal(writes, rig.RpcWriter.Calls);
        Assert.Equal(rulesBefore, Snapshot(rig.RpcRulesPath));
        Assert.Equal(backupBefore, Snapshot(rig.RpcRulesPath + ".bak"));
    }

    // Scenario: RPC-004/S-27 멈춤 요청 뒤에는 RPC 시작 경로를 새로 띄우지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-27")]
    public async Task Start_AfterStopRequested_StartsNothing()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.Build();
        var protection = rig.Host.Services.GetRequiredService<RpcProtectionHost>();
        await protection.StopAsync(CancellationToken.None);
        // When
        protection.Start();
        Thread.Sleep(300);
        // Then
        Assert.Equal(0, rig.Order.CountOf("RPC 감시 시작"));
        Assert.Equal(0, rig.Order.CountOf("RPC 문서 쓰기"));
        Assert.Equal(0, rig.Order.CountOf("RPC 파이프 시작"));
    }

    // Scenario: RPC-004/S-38 멈춘 뒤에 풀린 RPC 시작 경로는 공유 메모리와 파이프를 만들지 않고 오류도 남기지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-38")]
    public async Task Stop_WatchStartReleasedAfterStop_WritesNothingAndReportsNoError()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        using var block = new ManualResetEventSlim(false);
        rig.RpcWatch.Block = block;
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWatch.Starts == 1));
        rig.StopAndMeasure();
        // When
        block.Set();
        SpinWait.SpinUntil(() => rig.RpcWriter.Calls > 0 || rig.RpcPipe.Starts > 0 || rig.HasError("RPC 보호 시작 중 오류가"), TimeSpan.FromSeconds(1));
        // Then
        Assert.Equal(0, rig.RpcWriter.Calls);
        Assert.Equal(0, rig.RpcPipe.Starts);
        Assert.False(rig.HasError("RPC 보호 시작 중 오류가"));
        Assert.Null(rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
    }

    private static string Snapshot(string path) =>
        File.Exists(path) ? $"{Convert.ToHexString(File.ReadAllBytes(path))}@{File.GetLastWriteTimeUtc(path).Ticks}" : "(없음)";
}
