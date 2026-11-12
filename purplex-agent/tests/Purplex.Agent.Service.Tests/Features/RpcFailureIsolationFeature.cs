using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 한쪽 보호의 실패는 다른 쪽 보호와 서비스를 멈추지 않는다(RPC-004 BR-14, BR-18~BR-20).</summary>
public sealed class RpcFailureIsolationFeature
{
    // Scenario: RPC-004/S-21 RPC 시작 경로의 예외는 로그와 사유만 남기고 LDAP과 서비스는 계속 돈다
    [Fact]
    [Trait("Scenario", "RPC-004/S-21")]
    public async Task Start_RpcPipeStartThrows_LogsKindOnlyAndKeepsLdapAndHostRunning()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        rig.RpcPipe.Throw = new InvalidOperationException("비밀-메시지");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(rig.Log.Errors, "RPC 보호 시작 중 오류가 났습니다: InvalidOperationException");
        Assert.Equal(
            "RPC rules not applied by hook: 시작 경로 오류 (InvalidOperationException)",
            rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
        Assert.DoesNotContain(rig.Log.All, line => line.Contains("비밀-메시지", StringComparison.Ordinal));
        Assert.DoesNotContain(rig.Reasons!.Current, reason => reason.Contains("비밀-메시지", StringComparison.Ordinal));
        Assert.Equal(0, rig.Order.CountOf("RPC 주기 처리 시작"));
        Assert.Equal(1, rig.LdapEffects.Writes);
        Assert.Equal(1, rig.Attempt.Calls);
        Assert.Null(rig.Reason(StatusReasonSlot.Injection));
        Assert.False(rig.Get<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    // Scenario: RPC-004/S-22 LDAP 시작 경로의 예외는 RPC 시작 경로를 멈추지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-22")]
    public async Task Start_LdapOffsetsThrow_RpcPathStillCompletes()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        rig.Offsets.Failure = new InvalidOperationException("함수 위치 실패");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(rig.Log.Errors, "LDAP 보호 시작 중 오류가 났습니다: InvalidOperationException");
        Assert.Equal("DLL not injected into LSASS: 시작 경로 오류 (InvalidOperationException)", rig.Reason(StatusReasonSlot.Injection));
        Assert.Equal(1, rig.RpcWriter.Calls);
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Order.CountOf("RPC 주기 처리 시작"));
        Assert.Null(rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
    }

    // Scenario: RPC-004/S-23 RPC 버퍼 처리의 예외는 RPC 규칙 변경 처리와 다음 주기를 막지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-23")]
    public async Task Tick_RpcBufferItemThrowsOnce_RuleChangeAndNextCycleStillRun()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        rig.Log.ThrowOnceOnWarning("규칙 묶음 해시가 최근 문서와 다릅니다", new InvalidOperationException("버퍼 처리 실패"));
        rig.SendRpcLine(RpcEvents.CallLine(1234, "aaaaaaaaaaaaaaaa"), 1234);
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-B");
        rig.RpcWatch.Notify();
        rig.Tick(500);
        // When
        rig.Tick(100);
        // Then
        const string expectedError = "주기 처리 중 오류가 났습니다 (RPC 버퍼 처리): InvalidOperationException";
        Assert.True(StartPathRig.WaitUntil(() => rig.Log.Errors.Contains(expectedError)));
        Assert.Single(rig.Log.Errors, expectedError);
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Calls == 2));
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.Tick(100);
        Assert.True(StartPathRig.WaitUntil(() => rig.Transport.Received.Count == 1));
    }
}
