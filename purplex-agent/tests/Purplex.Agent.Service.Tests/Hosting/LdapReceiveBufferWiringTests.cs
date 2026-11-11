using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Hosting;

public sealed class LdapReceiveBufferWiringTests : IDisposable
{
    private const string FullWarning = "이벤트 수신 버퍼가 가득 차 새 이벤트를 버립니다 (상한 2개)";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-001/S-100 수신 버퍼가 가득 차면 경고 로그를 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-100")]
    public void AssembledReceiveBuffer_BeyondCapacity_LogsFullWarningOnce()
    {
        var log = new ListAgentLog();
        using var provider = BuildProvider(log);
        var buffer = provider.GetRequiredService<ReceiveBuffer>();

        for (var index = 0; index < 4; index++)
        {
            buffer.TryAdd(LdapEvents.Search(id: index));
        }

        Assert.Equal([FullWarning], log.Warnings);
    }

    private ServiceProvider BuildProvider(ListAgentLog log)
    {
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var values = new Dictionary<string, string?> { [SettingKeys.Prefix + SettingKeys.PipeEventBufferCapacity] = "2" };
        var services = new ServiceCollection();
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(values, context).Settings!);
        services.AddSingleton<IAgentLog>(log);
        LdapChannelWiring.AddLdapChannels(services, new ScriptedRules(), new FakeEventTransport());
        return services.BuildServiceProvider();
    }
}
