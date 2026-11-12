using System.IO.MemoryMappedFiles;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 호스트는 안전 잠금이 허락한 보호만 조립한다(RPC-004 BR-5, BR-8, BR-9, BR-21).
/// 로그 칸은 정보 로그를 " | "로 이어 적고 비어 있으면 로그가 없다는 뜻이다.
/// </summary>
public sealed class RpcSafetyGateFeature : IDisposable
{
    private const string RpcAccountReason = "RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다";
    private const string LdapAccountReason = "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다";
    private const string PipePath = @"\\.\pipe\PurplexRpcEvents";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: RPC-004/S-06 두 잠금의 거절 로그는 LDAP 먼저 RPC 다음이고 RPC가 거절되면 RPC 부품을 조립하지 않는다
    [Theory]
    [Trait("Scenario", "RPC-004/S-06")]
    [InlineData(true, "Both", "SYSTEM", "", true, null, null)]
    [InlineData(true, "Rpc", "SYSTEM", "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다", true, null, null)]
    [InlineData(true, "Ldap", "SYSTEM", "", false, null, null)]
    [InlineData(false, "Both", "SYSTEM", "서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다 | 서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다", false, null, null)]
    [InlineData(true, "Rpc", "NETWORK SERVICE", "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다 | SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)", false, RpcAccountReason, null)]
    [InlineData(true, "Both", "NETWORK SERVICE", "SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 NETWORK SERVICE) | SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)", false, RpcAccountReason, LdapAccountReason)]
    public void Build_ByGates_LogsRefusalsLdapFirstAndWiresRpcOnlyWhenAllowed(
        bool isService, string mode, string account, string logs, bool rpcWired, string? rpcReason, string? ldapReason)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { IsService = isService, Mode = mode, Account = account });
        // When
        rig.Build();
        // Then
        var expectedLogs = logs.Length == 0 ? [] : logs.Split(" | ");
        Assert.Equal(expectedLogs, rig.Log.Infos);
        Assert.Equal(rpcWired, rig.Host.Services.GetService(typeof(RpcApplyTracker)) is not null);
        Assert.Equal(rpcReason, rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
        Assert.Equal(ldapReason, rig.Reason(StatusReasonSlot.Injection));
        Assert.Equal(0, rig.RpcWriter.Calls + rig.RpcPipe.Starts + rig.RpcWatch.Starts);
        if (rpcReason is not null)
        {
            Assert.Single(rig.Log.Warnings, "상태 사유: " + rpcReason);
        }
    }

    // Scenario: RPC-004/S-07 서비스 모드가 아닌 호스트는 RPC 객체를 만들지 않는다
    [Theory]
    [Trait("Scenario", "RPC-004/S-07")]
    [InlineData("Rpc")]
    [InlineData("Both")]
    public async Task RunHost_NotServiceMode_CreatesNoRpcObjectsAndNoRulesFolder(string mode)
    {
        // Given
        _harness.IsService = false;
        _harness.EnvironmentVariables["PURPLEX_Agent__ProtectionMode"] = mode;
        Assert.False(File.Exists(PipePath), "개발 PC에 이미 RPC 운영 파이프가 있습니다");
        // When
        var exitCode = await _harness.RunHostUntilStoppedAsync();
        // Then
        Assert.Equal(0, exitCode);
        Assert.Throws<FileNotFoundException>(() => MemoryMappedFile.OpenExisting(@"Global\PurplexRpcRules"));
        Assert.Throws<WaitHandleCannotBeOpenedException>(() => EventWaitHandle.OpenExisting(@"Global\PurplexRpcRulesChanged"));
        Assert.False(File.Exists(PipePath));
        Assert.False(Directory.Exists(Path.Combine(_harness.ProgramDataDirectory, "rules")));
    }
}
