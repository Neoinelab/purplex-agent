using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 보호 모드와 안전 잠금(서비스 실행, SYSTEM 계정)이 Windows 필터 엔진을 열지 말지, 파일을 감시할지를 정한다. Rpc 모드(S-27)는 RPC-004가 합쳐진 뒤에 쓴다.</summary>
public sealed class PlatformFilterModeFeature
{
    // Scenario: RPC-005/S-25 Ldap 모드로 시작하면 우리 필터를 지우고 파일을 감시하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-25")]
    public async Task Start_LdapMode_RemovesOurFiltersAndDoesNotWatchFile()
    {
        // Given
        using var rig = new PlatformFilterRig(ProtectionMode.Ldap);
        rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        // When
        await rig.StartAsync();
        var sessionsAfterStart = rig.Engine.SessionsOpened;
        rig.Save(PlatformFilterFiles.EfsOnly);
        rig.Settle();
        // Then
        Assert.Empty(rig.Engine.OwnLines);
        Assert.True(rig.Engine.ProviderExists);
        Assert.True(rig.Engine.SublayerExists);
        Assert.Contains(Cleared("보호 모드 Ldap", 3, 3), rig.Log.Infos);
        Assert.False(rig.Watcher.Started);
        Assert.Equal(sessionsAfterStart, rig.Engine.SessionsOpened);
    }

    // Scenario: RPC-005/S-26 안전 잠금을 통과하지 못하면 Windows 필터 엔진을 열지 않는다
    [Theory]
    [Trait("Scenario", "RPC-005/S-26")]
    [InlineData(ProtectionMode.Both, false, "SYSTEM")]
    [InlineData(ProtectionMode.Both, true, "Administrator")]
    [InlineData(ProtectionMode.Ldap, false, "SYSTEM")]
    [InlineData(ProtectionMode.Ldap, true, "Administrator")]
    [InlineData(ProtectionMode.Rpc, false, "SYSTEM")]
    [InlineData(ProtectionMode.Rpc, true, "Administrator")]
    public async Task Start_SafetyGateRejects_NeverOpensEngineOrReadsAuditPolicy(ProtectionMode mode, bool isService, string account)
    {
        // Given
        using var rig = new PlatformFilterRig(mode, isService, account);
        rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        // When
        await rig.StartAsync();
        // Then
        Assert.Equal(0, rig.Engine.SessionsOpened);
        Assert.Equal(PlatformFilterRig.B3Lines, rig.Engine.OwnLines);
        Assert.Equal(0, rig.Audit.Reads);
    }

    // Scenario: RPC-005/S-29 시작 때 Windows 적용이 실패해도 다른 시작 단계는 진행된다
    [Fact]
    [Trait("Scenario", "RPC-005/S-29")]
    public async Task Start_EngineOpenFails_StillStartsLdapProtectionAndWatchesFile()
    {
        // Given
        using var platform = PlatformFilterRig.Detached();
        platform.Engine.FailAt(PlatformFilterStep.OpenEngine, 0x000006D9);
        platform.WriteBytes(PlatformFilterRig.B3Bytes());
        using var host = new ProtectionHostRig(customize: platform.Register);
        platform.Attach(host.Provider);
        // When
        await platform.StartAsync();
        await host.Lifecycle.StartAsync(CancellationToken.None);
        // Then
        Assert.Contains(ApplyFailed("엔진 열기", "0x000006D9"), platform.Log.Errors);
        Assert.True(host.WaitUntilCalled("파일 감시 시작"));
        Assert.True(platform.Watcher.Started);
        await host.Lifecycle.StopAsync(CancellationToken.None);
        await platform.StopAsync();
    }
}
