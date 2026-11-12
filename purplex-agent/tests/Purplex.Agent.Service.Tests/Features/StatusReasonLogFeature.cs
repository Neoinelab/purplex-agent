using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 상태 사유가 바뀌면 운영자가 로그로 본다(LDAP-002 BR-99). 대체: 함수 위치 포트와 전송 창구, 환경(주입).
/// 실제 등록 함수 <c>LdapChannelWiring.AddLdapChannels</c>가 만든 상태 사유 모음이 등록된 에이전트 로그를 쓰는지 본다.
/// </summary>
public sealed class StatusReasonLogFeature : IDisposable
{
    private const string TimeoutReason = "DLL not injected into LSASS: protection_added 시간 초과 (30초)";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-002/S-79 서비스 모드 호스트의 상태 사유는 에이전트 로그에 남는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-79")]
    public void RegisteredStatusReasons_SetInjectionReason_WritesOneWarningToAgentLog()
    {
        // Given
        var log = new ListAgentLog();
        using var provider = GivenServiceContainerWithLdapChannels(log);
        // When
        provider.GetRequiredService<StatusReasons>().Set(StatusReasonSlot.Injection, TimeoutReason);
        // Then
        Assert.Equal(["상태 사유: " + TimeoutReason], log.Warnings);
    }

    private ServiceProvider GivenServiceContainerWithLdapChannels(ListAgentLog log)
    {
        var services = new ServiceCollection();
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(new Dictionary<string, string?>(), context).Settings!);
        services.AddSingleton<IAgentLog>(log);
        LdapChannelWiring.AddLdapChannels(services, new ScriptedRules(), new FakeEventTransport());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
