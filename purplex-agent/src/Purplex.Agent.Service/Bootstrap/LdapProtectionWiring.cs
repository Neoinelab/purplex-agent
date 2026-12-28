using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Files;
using Purplex.Agent.Infrastructure.Markers;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// LDAP 보호 시작 경로(LDAP-002)의 구성 요소를 등록한다. <see cref="LdapChannelWiring.AddLdapChannels(IServiceCollection, IEventTransport)"/> 다음에 부른다.
/// 이 함수가 등록하지 않는 포트(제거 신호, 주입 포트·시도, 심볼, ntdsai.dll 파일과 LSASS에 올라간 머리말 읽기)는 호출하는 쪽이 등록해야 한다.
/// 호출하는 쪽이 <see cref="ExecutionEnvironment"/>, <see cref="AgentSettings"/>, <see cref="IAgentLog"/>, <see cref="TimeProvider"/>를 먼저 등록해야 한다.
/// </summary>
public static class LdapProtectionWiring
{
    private const string MarkerFileName = "ldap-start-marker.json";
    internal const string TargetFileName = "lsass.exe";

    public static string CriticalImagePath => Path.Combine(Environment.SystemDirectory, TargetFileName);

    public static void AddLdapProtection(IServiceCollection services)
    {
        AddSharedServices(services);
        AddStartPath(services);
        ProtectionPortWiring.AddPorts(services);
        ProtectionPortWiring.AddEventRuntime(services);
        services.TryAddSingleton<AgentStartLog>();
        services.AddTransient<BackgroundStartPath>();
        services.AddSingleton<LdapProtectionHost>();
        services.TryAddSingleton<ProtectionSupervisor>();
    }

    /// <summary>함수 위치 포트를 심볼 계산으로 등록한다. 계산은 서비스 실행 한 번에 한 번만 한다(BR-20). 함수 위치 포트를 따로 등록하는 호출자는 부르지 않는다.</summary>
    public static void AddHookOffsets(IServiceCollection services)
    {
        services.AddSingleton<FunctionOffsetCalculator>();
        services.AddSingleton<IHookOffsetsSource>(provider => new OnceOffsetsSource(new SymbolOffsetsSource(
            provider.GetRequiredService<FunctionOffsetCalculator>(),
            provider.GetRequiredService<AgentSettings>().SymbolSearchPath)));
    }

    private static void AddSharedServices(IServiceCollection services)
    {
        AddCommonInjection(services);
        services.TryAddSingleton<LdapInjectionState>();
        services.AddSingleton(provider => ConnectMarkerToProtection(
            new ProtectionWaiter(provider.GetRequiredService<PathServices>()),
            provider.GetRequiredService<LsassInjectionCoordinator>(),
            provider.GetRequiredService<LdapInjectionState>()));
        services.AddSingleton<IFileProbe, PhysicalFileProbe>();
        services.AddSingleton(provider => new InjectionPlan(
            CriticalImagePath,
            provider.GetRequiredService<AgentSettings>().LdapHookDllPath));
    }

    internal static void AddCommonInjection(IServiceCollection services)
    {
        services.TryAddSingleton<ICrashMarkerFile>(provider => new CrashMarkerFile(
            Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, MarkerFileName)));
        services.TryAddSingleton<CrashMarkerKeeper>();
        services.TryAddSingleton(provider => new LsassInjectionCoordinator(
            provider.GetRequiredService<CrashMarkerKeeper>(),
            Participants(provider.GetRequiredService<AgentSettings>().ProtectionMode)));
    }

    private static string[] Participants(ProtectionMode mode) => mode switch
    {
        ProtectionMode.Ldap => ["ldap"],
        ProtectionMode.Rpc => ["rpc"],
        _ => ["ldap", "rpc"],
    };

    /// <summary>보호 시작·해제 알림이 표시 파일의 10분 재기를 따르게 잇는다(BR-46). 주기 처리의 표시 확인이 지울 때를 본다.</summary>
    private static ProtectionWaiter ConnectMarkerToProtection(ProtectionWaiter waiter, LsassInjectionCoordinator keeper, LdapInjectionState injection)
    {
        waiter.ProtectionAdded += (_, _) => keeper.ProtectionAdded("ldap");
        waiter.ProtectionRemoved += (_, _) => keeper.ProtectionRemoved("ldap");
        waiter.ConnectionChanged += (_, connected) =>
        {
            if (connected)
            {
                keeper.ReportLdapConnection();
            }
        };
        // 상태 정보의 dllInjected: 시작 보고 뒤 해제나 연결 끊김이 없었으면 참이다(HEALTH-001 BR-20).
        waiter.ProtectionAdded += (_, _) => injection.OnProtectionAdded();
        waiter.ProtectionRemoved += (_, _) => injection.OnProtectionRemoved("해제 보고");
        waiter.ConnectionChanged += (_, connected) =>
        {
            if (!connected)
            {
                injection.OnProtectionRemoved("연결 끊김");
            }
        };
        return waiter;
    }

    private static void AddStartPath(IServiceCollection services)
    {
        services.TryAddSingleton<ILoadedBuildCheck, NtdsaiBuildCheck>();
        services.AddSingleton(provider => new NewPathPorts(
            new BuildCheckedAttempt(provider.GetRequiredService<IInjectionAttempt>(), provider.GetRequiredService<ILoadedBuildCheck>()),
            provider.GetRequiredService<CrashMarkerKeeper>(),
            provider.GetRequiredService<ProtectionWaiter>())
        {
            Coordinator = provider.GetRequiredService<LsassInjectionCoordinator>(),
        });
        services.AddSingleton<NewInjectionPath>();
        services.AddSingleton(provider => new ReconnectPath(new ReconnectPorts(
            provider.GetRequiredService<CrashMarkerKeeper>(),
            provider.GetRequiredService<ProtectionWaiter>(),
            provider.GetRequiredService<LsassInjectionCoordinator>()), provider.GetRequiredService<PathServices>()));
        services.AddSingleton(provider => new InjectionRunners(
            provider.GetRequiredService<NewInjectionPath>(),
            provider.GetRequiredService<ReconnectPath>(),
            provider.GetRequiredService<PathServices>())
        {
            Coordinator = provider.GetRequiredService<LsassInjectionCoordinator>(),
        });
        services.AddSingleton<InjectionRoutes>();
        services.AddSingleton<InjectionStartup>();
        services.AddSingleton<ReinjectionPorts>();
        services.AddSingleton<LdapReinjection>();
        services.AddSingleton(provider => new InjectionPreparer(
            provider.GetRequiredService<IUnloadSignal>(),
            ProtectionPortWiring.CreateRecordingSink(provider),
            ProtectionPortWiring.CreateWorkStartingPipe(provider)));
        services.AddSingleton<StartupRejectionReporter>();
        services.AddSingleton(provider => new StartPathFailureReporter(
            provider.GetRequiredService<PathServices>(), StartPathFailureProfile.Ldap));
        PortalRuleWiring.AddTurns(services);
        services.AddSingleton<StartupHandoff>();
        services.AddSingleton<LdapStartGuard>();
        services.AddSingleton<RuleWatchStart>();
        services.AddSingleton<StartupRuleStep>();
        services.AddSingleton<InjectionStep>();
        services.AddSingleton<StartPathSteps>();
        services.AddSingleton<LdapProtectionRunner>();
        services.AddSingleton<ProtectionWorkers>();
    }
}
