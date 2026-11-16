using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Hosting;

/// <summary>설정 값 하나가 LDAP과 RPC 공유 메모리 쓰기 설정에 함께 넘어가는지 조립 결과로 확인한다(LDAP-005 BR-5).</summary>
public sealed class CounterReportIntervalWiringTests : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-005/S-05 설정 값 하나가 LDAP과 RPC 공유 메모리 쓰기에 함께 넘어간다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-05")]
    public void Assembly_ReportIntervalSetTo10_GivesBothSlotSettingsTenAndKeepsEachLineLimit()
    {
        using var provider = BuildProvider();

        var ldap = provider.GetRequiredService<SharedRuleSlotSettings>();
        var rpc = provider.GetRequiredKeyedService<SharedRuleSlotSettings>(RpcChannelWiring.ServiceKey);

        Assert.Equal(10, ldap.CounterReportIntervalSec);
        Assert.Equal(10, rpc.CounterReportIntervalSec);
        Assert.Equal(65536, ldap.EventQueueMaxLines);
        Assert.Equal(8192, rpc.EventQueueMaxLines);
    }

    private ServiceProvider BuildProvider()
    {
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var values = new Dictionary<string, string?> { [SettingKeys.Prefix + "DllCounterReportIntervalSec"] = "10" };
        var services = new ServiceCollection();
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(values, context).Settings!);
        services.AddSingleton<IAgentLog>(new ListAgentLog());
        LdapChannelWiring.AddLdapChannels(services, new ScriptedRules(), new FakeEventTransport());
        RpcChannelWiring.AddRpcChannels(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
