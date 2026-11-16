using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using Serilog;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 조사 작업은 등록 함수까지만 있고 RPC 통로와 같은 적용 추적기·상태 사유 모음을 쓴다(RPC-002 BR-37). 대체: 프로세스 정보 포트(Fake), 시계(Fake).</summary>
public sealed class InjectionProbeWiringFeature : IAsyncDisposable
{
    private ProbeWiringRig? _rig;

    public async ValueTask DisposeAsync()
    {
        if (_rig is not null)
        {
            await _rig.DisposeAsync();
        }
    }

    // Scenario: RPC-002/S-51 기본 호스트 조립에는 조사 작업이 있다
    [Fact]
    [Trait("Scenario", "RPC-002/S-51")]
    public void DefaultHost_ServiceModeBothSystem_HasProbeJob()
    {
        // Given
        using var harness = AgentHarness.WithRulesLibrary();
        harness.IsService = true;
        harness.AccountName = "SYSTEM";
        var environment = harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().CreateLogger();
        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);
        // When
        var found = host.Services.GetService(typeof(InjectionProbeJob));
        // Then
        Assert.NotNull(found);
        Assert.Equal(ProtectionMode.Both, loaded.Settings!.ProtectionMode);
    }

    // Scenario: RPC-002/S-52 조사 작업은 RPC 통로의 적용 추적기와 상태 사유 모음을 함께 쓴다
    [Fact]
    [Trait("Scenario", "RPC-002/S-52")]
    public void ProbeJob_SharesTrackerAndReasonsWithRpcChannels()
    {
        // Given
        _rig = new ProbeWiringRig(ProtectionMode.Both, 60);
        _rig.Port.Add(1234, "spoolsv.exe", ProbeSamples.Injected());
        _rig.Provider.GetRequiredService<RpcApplyTracker>().DocumentWritten(new RpcPublishedDocument(7, "00c1a2b3d4e5f607", 2));
        _rig.Start();
        // When
        _rig.Driver.Tick(60);
        _rig.Driver.Tick(60);
        // Then
        Assert.Equal(
            "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))",
            _rig.NoReport);
    }
}
