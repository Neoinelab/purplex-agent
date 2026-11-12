using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using Serilog;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 운영자의 뜻이 분명할 때만 Windows 필터를 바꾼다(정상 파일, 파일 없음, 빈 규칙).
/// 실제 Core·실제 purplex-rules.dll·실제 파일을 쓰고 Windows 필터 엔진·감사 정책·파일 감시만 Fake로 바꾼다(<see cref="PlatformFilterRig"/>).
/// </summary>
public sealed class PlatformFilterApplyFeature : IDisposable
{
    private readonly PlatformFilterRig _rig = new();

    public void Dispose() => _rig.Dispose();

    // Scenario: RPC-005/S-10 정상 파일로 시작하면 계획을 한 트랜잭션으로 적용하고 사유를 끈다
    [Fact]
    [Trait("Scenario", "RPC-005/S-10")]
    public async Task Start_B3File_AppliesPlanInOneCommittedTransactionAndClearsReason()
    {
        // Given
        _rig.Engine.WithForeignFilter();
        var foreignBefore = _rig.Engine.ForeignFilters;
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        // When
        await _rig.StartAsync();
        // Then
        Assert.Single(_rig.Engine.CommittedTransactions);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.True(_rig.Engine.ProviderExists);
        Assert.True(_rig.Engine.SublayerExists);
        Assert.Equal(foreignBefore, _rig.Engine.ForeignFilters);
        Assert.Contains(Applied(3, 3, 3, PlatformFilterRig.B3Hash()), _rig.Log.Infos);
        Assert.Null(_rig.PlatformReason);
    }

    // Scenario: RPC-005/S-10 정상 파일로 시작하면 계획을 한 트랜잭션으로 적용하고 사유를 끈다
    [Fact]
    [Trait("Scenario", "RPC-005/S-10")]
    public void BuildHost_ServiceModeAndGatePassed_ContainsThePlatformFilterService()
    {
        // Given
        using var harness = AgentHarness.WithRulesLibrary();
        harness.IsService = true;
        harness.AccountName = "SYSTEM";
        var environment = harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().CreateLogger();
        // When
        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);
        // Then
        Assert.Contains(host.Services.GetServices<IHostedService>(), service => service is PlatformFilterService);
    }

    // Scenario: RPC-005/S-11 운영 중에 파일을 지우면 우리 필터만 지우고 공급자와 하위 계층은 남긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-11")]
    public async Task FileDeleted_RemovesOnlyOurFiltersAndKeepsProviderAndSublayer()
    {
        // Given
        _rig.WithB3Installed().Engine.WithForeignFilter();
        var foreignBefore = _rig.Engine.ForeignFilters;
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        // When
        _rig.Delete();
        _rig.Settle();
        // Then
        Assert.Empty(_rig.Engine.OwnLines);
        Assert.True(_rig.Engine.ProviderExists);
        Assert.True(_rig.Engine.SublayerExists);
        Assert.Equal(foreignBefore, _rig.Engine.ForeignFilters);
        Assert.Contains(Cleared("파일 없음", 3, 3), _rig.Log.Infos);
        Assert.Null(_rig.PlatformReason);
    }

    // Scenario: RPC-005/S-12 rules가 빈 목록인 파일로 시작하면 우리 필터를 지운다
    [Fact]
    [Trait("Scenario", "RPC-005/S-12")]
    public async Task Start_EmptyRulesFile_RemovesOurFilters()
    {
        // Given
        _rig.WithB3Installed();
        _rig.WriteFile(PlatformFilterFiles.EmptyRules);
        // When
        await _rig.StartAsync();
        // Then
        Assert.Empty(_rig.Engine.OwnLines);
        Assert.Contains(Cleared("규칙 없음", 3, 3), _rig.Log.Infos);
        Assert.Null(_rig.PlatformReason);
    }
}
