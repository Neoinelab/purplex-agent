using System.IO.MemoryMappedFiles;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 2a의 구성 요소는 호스트 시작 경로를 바꾸지 않고 준비된다. 대체: 함수 위치 포트와 전송 창구(2a에 실제 구현이 없음), 환경(주입).
/// 등록 함수 <c>LdapChannelWiring.AddLdapChannels(IServiceCollection, IHookOffsetsSource, IEventTransport)</c>(Service/Bootstrap)가 계약이다.
/// 호출하는 쪽은 <see cref="ExecutionEnvironment"/>, <see cref="AgentSettings"/>, <see cref="IAgentLog"/>를 먼저 등록한다.
/// </summary>
public sealed class LdapChannelWiringFeature : IDisposable
{
    private const string OperationalMemoryName = @"Global\PurplexLdapRules";
    private const string OperationalPipeName = @"\\.\pipe\PurplexLdapEvents";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-001/S-77 호스트 시작은 공유 메모리와 파이프를 만들지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-77")]
    public async Task DefaultHost_StartAndStop_CreatesNoSharedMemoryOrPipe()
    {
        // Given
        GivenNoOperationalObjectsExistBeforehand();
        // When
        var exitCode = await WhenDefaultHostStartsAndStops();
        // Then
        Assert.Equal(0, exitCode);
        ThenNoOperationalObjectExists();
    }

    // Scenario: LDAP-001/S-77 호스트 시작은 공유 메모리와 파이프를 만들지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-77")]
    public void RegistrationFunction_BuildsContainerWithApplyAndEventPathComponents()
    {
        // Given
        var services = GivenServicesWithEnvironmentSettingsAndLog();
        var rules = new ScriptedRules();
        // When
        using var provider = WhenLdapChannelsAreRegistered(services, rules, new FakeEventTransport());
        // Then
        ThenComponentsCanBeResolved(provider);
    }

    private static void GivenNoOperationalObjectsExistBeforehand()
    {
        Assert.False(File.Exists(OperationalPipeName), "개발 PC에 이미 운영 파이프가 있습니다");
    }

    private Task<int> WhenDefaultHostStartsAndStops() => _harness.RunHostUntilStoppedAsync();

    private static void ThenNoOperationalObjectExists()
    {
        Assert.Throws<FileNotFoundException>(() => MemoryMappedFile.OpenExisting(OperationalMemoryName));
        Assert.False(File.Exists(OperationalPipeName));
    }

    private ServiceCollection GivenServicesWithEnvironmentSettingsAndLog()
    {
        var services = new ServiceCollection();
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var settings = AgentSettingsFactory.Create(new Dictionary<string, string?>(), context).Settings!;
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(settings);
        services.AddSingleton<IAgentLog>(new ListAgentLog());
        return services;
    }

    private static ServiceProvider WhenLdapChannelsAreRegistered(ServiceCollection services, ScriptedRules rules, FakeEventTransport transport)
    {
        LdapChannelWiring.AddLdapChannels(services, rules, transport);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    private static void ThenComponentsCanBeResolved(ServiceProvider provider)
    {
        Assert.NotNull(provider.GetRequiredService<RuleApplier>());
        Assert.NotNull(provider.GetRequiredService<ApplyTracker>());
        Assert.NotNull(provider.GetRequiredService<RuleChangeProcessor>());
        Assert.NotNull(provider.GetRequiredService<EventProducer>());
        Assert.NotNull(provider.GetRequiredService<EventConsumer>());
    }
}
