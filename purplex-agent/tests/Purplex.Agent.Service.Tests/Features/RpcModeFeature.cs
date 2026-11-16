using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 보호 모드가 켠 쪽만 시작한다(RPC-004 BR-1~BR-4). 실제 Core·Service 조립 위에 OS 경계만 Fake로 바꾼 호스트를 쓴다.
/// </summary>
public sealed class RpcModeFeature
{
    private static readonly string[] LdapCalls =
    [
        "함수 위치 계산", "제거 신호 끄기", "LDAP 파이프 시작", "LDAP 감시 시작", "LDAP 주기 처리 시작",
    ];

    // Scenario: RPC-004/S-01 보호 모드마다 켜지는 시작 경로가 다르다
    [Theory]
    [Trait("Scenario", "RPC-004/S-01")]
    [InlineData("Ldap", 1, 0, 0, "ldap")]
    [InlineData("Rpc", 0, 1, 1, "rpc")]
    [InlineData("Both", 1, 1, 1, "ldap,rpc")]
    public async Task Start_ByProtectionMode_RunsOnlyEnabledPaths(string mode, int ldap, int rpcWrite, int rpcPipe, string watched)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = mode });
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Equal(ldap, rig.Order.CountOf("함수 위치 계산"));
        Assert.Equal(rpcWrite, rig.RpcWriter.Calls);
        Assert.Equal(rpcPipe, rig.RpcPipe.Starts);
        var keys = new List<string>();
        if (rig.LdapWatch.Starts > 0)
        {
            keys.Add("ldap");
        }

        if (rig.RpcWatch.Starts > 0)
        {
            keys.Add("rpc");
        }

        Assert.Equal(watched, string.Join(',', keys));
        Assert.Equal(1, rig.Consumer.Starts);
    }

    // Scenario: RPC-004/S-01 보호 모드마다 켜지는 시작 경로가 다르다
    [Fact]
    [Trait("Scenario", "RPC-004/S-01")]
    public async Task Start_BothPathsReachConsumerStep_OnlyOneConsumerTakesFromQueue()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both", RealLoops = true, BlockFirstSend = true });
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 2);
        rig.WaitForLdapPath(timers: 2);
        // When
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.Tick(100);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.Transport.Received.Count >= 1));
        Thread.Sleep(300);
        Assert.Single(rig.Transport.Received);
        rig.Transport.Unblock();
        Assert.True(StartPathRig.WaitUntil(() => rig.Transport.Received.Count == 2));
    }

    // Scenario: RPC-004/S-02 Ldap 모드에는 RPC 로그도 사유도 객체도 없다
    [Theory]
    [Trait("Scenario", "RPC-004/S-02")]
    [InlineData("SYSTEM", null)]
    [InlineData("NETWORK SERVICE", "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다")]
    public async Task Start_LdapMode_LeavesNoRpcLogReasonOrObject(string account, string? ldapReason)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Ldap", Account = account });
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        rig.StopAndMeasure();
        // Then
        // Windows 내장 RPC 필터는 Ldap 모드에서 자기 필터를 지우므로(RPC-005 BR-30) 그 줄은 RPC 통로의 로그가 아니다.
        Assert.DoesNotContain(
            rig.Log.All,
            line => line.Contains("RPC", StringComparison.Ordinal) && !line.StartsWith("Windows 내장 RPC 필터", StringComparison.Ordinal));
        Assert.Null(rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
        Assert.Null(rig.Reason(StatusReasonSlot.RpcRulesFileInvalid));
        Assert.Equal(0, rig.RpcWriter.Calls);
        Assert.Equal(0, rig.RpcPipe.Starts);
        Assert.Equal(ldapReason, rig.Reason(StatusReasonSlot.Injection));
    }

    // Scenario: RPC-004/S-03 Rpc 모드는 LDAP 쪽을 하나도 건드리지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-03")]
    public async Task Start_RpcMode_TouchesNothingOfLdap()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(rig.Log.Infos, "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다");
        Assert.All(LdapCalls, call => Assert.Equal(0, rig.Order.CountOf(call)));
        Assert.Equal(0, rig.LdapEffects.Writes);
        Assert.Null(rig.Host.Services.GetService(typeof(ApplyTracker)));
        Assert.Null(rig.Reason(StatusReasonSlot.Injection));
    }

    // Scenario: RPC-004/S-04 보호 모드에 따라 주입 조사 작업을 조립한다
    [Theory]
    [Trait("Scenario", "RPC-004/S-04")]
    [InlineData("Ldap", false)]
    [InlineData("Rpc", true)]
    [InlineData("Both", true)]
    public void Build_ProtectionMode_RegistersProbeForRpc(string mode, bool expected)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = mode });
        // When
        rig.Build();
        var found = rig.Host.Services.GetService(typeof(InjectionProbeJob));
        // Then
        Assert.Equal(expected, found is not null);
    }
}
