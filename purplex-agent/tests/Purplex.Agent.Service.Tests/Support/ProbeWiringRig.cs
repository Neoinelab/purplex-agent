using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// RPC 통로 등록 함수 뒤에 조사 작업 등록 함수를 불러 조립한 서비스 목록(RPC-002 BR-37). 계약:
/// <c>InjectionProbeWiring.AddInjectionProbe(IServiceCollection)</c>(Service/Bootstrap)는 <see cref="InjectionProbeJob"/>·<see cref="InjectionProbeCache"/>를 등록하고
/// 미리 등록된 <see cref="IProcessInfoPort"/>·<see cref="TimeProvider"/>·<see cref="AgentSettings"/>·<see cref="StatusReasons"/>·<see cref="RpcApplyTracker"/>를 그대로 쓴다.
/// <see cref="IProcessInfoPort"/>가 이미 있으면 덮어쓰지 않는다(없을 때만 Windows 어댑터를 등록한다).
/// </summary>
internal sealed class ProbeWiringRig : IAsyncDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    private readonly bool _enabled;

    public ProbeWiringRig(ProtectionMode mode, int intervalSec)
    {
        _enabled = mode != ProtectionMode.Ldap && intervalSec >= 1;
        Port = new FakeProcessInfoPort(Clock);
        Provider = Build(mode, intervalSec);
        Job = Provider.GetRequiredService<InjectionProbeJob>();
        Driver = new ProbeClockDriver(Clock, Port, Provider.GetRequiredService<InjectionProbeCache>());
    }

    public ManualTimeProvider Clock { get; } = new();

    public FakeProcessInfoPort Port { get; }

    public ServiceProvider Provider { get; }

    public InjectionProbeJob Job { get; }

    public ProbeClockDriver Driver { get; }

    public InjectionProbeCache Cache => Provider.GetRequiredService<InjectionProbeCache>();

    public StatusReasons Reasons => Provider.GetRequiredService<StatusReasons>();

    public string? NoReport => Reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    /// <summary>조사 작업을 시작한다. 조사하는 설정이면 첫 기다림이 걸릴 때까지 기다린다.</summary>
    public void Start()
    {
        Job.Start();
        if (_enabled)
        {
            Driver.WaitUntilArmed();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Job.StopAsync();
        await Provider.DisposeAsync();
        _harness.Dispose();
    }

    private ServiceProvider Build(ProtectionMode mode, int intervalSec)
    {
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var values = new Dictionary<string, string?>
        {
            ["Agent:ProtectionMode"] = mode.ToString(),
            ["Agent:RpcInjectionProbeIntervalSec"] = intervalSec.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        var services = new ServiceCollection();
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(values, context).Settings!);
        services.AddSingleton<IAgentLog>(new ListAgentLog());
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IProcessInfoPort>(Port);
        LdapChannelWiring.AddLdapChannels(services, new ScriptedRules(), new FakeEventTransport());
        RpcChannelWiring.AddRpcChannels(services);
        InjectionProbeWiring.AddInjectionProbe(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
