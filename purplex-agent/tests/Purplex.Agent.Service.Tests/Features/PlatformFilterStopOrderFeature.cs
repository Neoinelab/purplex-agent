using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 서비스가 멈출 때 보호 경로를 먼저 멈추고 내장 필터는 남은 시간만 기다린다(RPC-005 BR-33). 호스트 조립을 거친 호스트에서 멈춤 순서를 본다.
/// 시간은 시험이 직접 옮기지 않고(옮기면 내장 필터의 기다림 제한이 먼저 끝날 수 있다) 조건이 생기기를 기다린다.
/// </summary>
public sealed class PlatformFilterStopOrderFeature
{
    private static readonly string[] ProtectionStops =
        ["LDAP 파이프 멈춤", "RPC 파이프 멈춤", "LDAP 주기 처리 멈춤", "RPC 주기 처리 멈춤", "consumer 멈춤"];

    // Scenario: RPC-005/S-64 서비스가 멈출 때 보호 경로를 먼저 멈추고 내장 필터는 남은 시간만 기다린다
    [Fact]
    [Trait("Scenario", "RPC-005/S-64")]
    public async Task Stop_StartupTransactionStillHeld_StopsProtectionPathsFirstAndKeepsFilters()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both", RealRules = true });
        var engine = rig.PlatformFilters.Engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true));
        Directory.CreateDirectory(Path.GetDirectoryName(rig.PlatformFiltersPath)!);
        File.WriteAllBytes(rig.PlatformFiltersPath, PlatformFilterRig.B3Bytes());
        File.SetLastWriteTimeUtc(rig.PlatformFiltersPath, PlatformFilterRig.FileTime.UtcDateTime);
        engine.HoldNextCommit();
        await rig.StartAsync();
        rig.WaitForPaths();
        Assert.True(engine.WaitUntilCommitHeld(TimeSpan.FromSeconds(10)));
        var service = rig.Host.Services.GetRequiredService<PlatformFilterService>();
        var sessions = engine.SessionsOpened;
        // When
        var stop = rig.BeginStop();
        // Then 트랜잭션이 풀리지 않은 동안 보호 경로가 모두 멈춘다.
        var stopped = StartPathRig.WaitUntil(() => ProtectionStops.All(call => rig.Order.CountOf(call) > 0));
        var stillHeld = !service.StartupCompleted.IsCompleted && !stop.IsCompleted;
        engine.ReleaseCommit();
        rig.FinishStop(stop);
        Assert.True(stopped, "트랜잭션을 풀기 전에 보호 경로가 멈추지 않았습니다");
        Assert.True(stillHeld);
        await stop;
        // And 멈춤이 예외 없이 끝나고 우리 필터는 그대로다.
        Assert.Equal(PlatformFilterRig.B3Lines, engine.OwnLines);
        Assert.Equal(sessions, engine.SessionsOpened);
        Assert.Single(engine.Transactions);
    }
}
