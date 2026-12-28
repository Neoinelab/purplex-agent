using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// RPC 통로의 구성 요소를 등록한다(RPC-001 BR-63). 안전 잠금이 RPC를 허락한 호스트에서만 부른다(RPC-004 BR-8).
/// LDAP과 겹치는 종류(규칙 파일, 처리량 제한, 해시 감시, 카운터)는 키 <see cref="Key"/>로 따로 등록해 LDAP 인스턴스를 공유하지 않는다.
/// 공유하는 것은 상태 사유 모음, 정규화 파이프라인, 메모리 큐뿐이다(BR-32, BR-57).
/// 공용 부품(<see cref="SharedChannelWiring"/>) 뒤에 부른다. 시작 경로는 <c>RpcProtectionWiring</c>이 맡는다.
/// </summary>
public static class RpcChannelWiring
{
    /// <summary>LDAP 인스턴스와 겹치는 종류를 따로 등록하는 키.</summary>
    public const string ServiceKey = "rpc";
    private const string Key = ServiceKey;
    private const int ManagementBufferCapacity = 1024;

    public static void AddRpcChannels(IServiceCollection services)
    {
        services.AddSingleton(provider => new RpcLogGate(
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>()));
        AddRuleFiles(services);
        AddApplyPath(services);
        AddEventPath(services);
        AddPipes(services);
    }

    private static void AddRuleFiles(IServiceCollection services)
    {
        services.AddKeyedSingleton(Key, (provider, _) => new RuleFileStore(
            provider.GetRequiredService<AgentSettings>().RpcRulesPath,
            provider.GetRequiredService<IRuleFileSystem>()));
        services.AddKeyedSingleton(Key, (_, _) => new RuleFileBaseline());
        services.AddSingleton<RpcDocumentFactory>();
        services.AddSingleton(provider => new RpcStartupSelector(
            provider.GetRequiredKeyedService<RuleFileStore>(Key),
            provider.GetRequiredService<RpcDocumentFactory>(),
            provider.GetRequiredService<StatusReasons>()));
    }

    private static void AddApplyPath(IServiceCollection services)
    {
        services.AddKeyedSingleton(Key, (provider, _) => SharedRuleSlotSettings.ForRpc(provider.GetRequiredService<AgentSettings>()) with { DebugLogging = DebugMode.Of(provider) });
        services.AddSingleton<IHookDebugTarget>(provider => provider.GetRequiredKeyedService<LazySharedRuleWriter>(Key));
        services.AddKeyedSingleton(Key, (provider, _) => new LazySharedRuleWriter(
            ChannelProfiles.RpcProduction,
            provider.GetRequiredKeyedService<SharedRuleSlotSettings>(Key)));
        services.AddKeyedSingleton(Key, (provider, _) => RulesetHashWatch.ForRpc(
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<RpcLogGate>()));
        services.TryAddSingleton<RpcAttemptLedger>();
        services.AddSingleton(provider => new RpcApplyTracker(new RpcApplyTrackerOptions
        {
            Reasons = provider.GetRequiredService<StatusReasons>(),
            Log = provider.GetRequiredService<IAgentLog>(),
            Gate = provider.GetRequiredService<RpcLogGate>(),
            HashWatch = provider.GetRequiredKeyedService<RulesetHashWatch>(Key),
            Ledger = provider.GetRequiredService<PublishedRuleLedger>(),
            Clock = provider.GetRequiredService<TimeProvider>(),
            Attempts = provider.GetRequiredService<RpcAttemptLedger>(),
            Trace = provider.GetService<IDiagnosticTrace>(),
        }));
        services.AddSingleton<IRpcReportHandler>(provider => provider.GetRequiredService<RpcApplyTracker>());
        services.AddSingleton(provider => new RpcRuleApplier(
            provider.GetRequiredService<RpcDocumentFactory>(),
            provider.GetRequiredKeyedService<LazySharedRuleWriter>(Key),
            provider.GetRequiredService<RpcApplyTracker>()));
        services.AddKeyedSingleton(Key, (provider, _) => new RuleChangeProcessor(
            provider.GetRequiredKeyedService<RuleFileStore>(Key),
            provider.GetRequiredService<RpcRuleApplier>(),
            new RuleChangeOptions
            {
                Clock = provider.GetRequiredService<TimeProvider>(),
                Reasons = provider.GetRequiredService<StatusReasons>(),
                Log = provider.GetRequiredService<IAgentLog>(),
                Baseline = provider.GetRequiredKeyedService<RuleFileBaseline>(Key),
                InvalidSlot = StatusReasonSlot.RpcRulesFileInvalid,
            }));
    }

    private static void AddEventPath(IServiceCollection services)
    {
        services.AddKeyedSingleton(Key, (provider, _) => new EventThrottle(
            provider.GetRequiredService<AgentSettings>().MaxEventsPerSecond,
            provider.GetRequiredService<TimeProvider>()));
        services.AddKeyedSingleton(Key, (provider, _) => new RuntimeCounters(provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(provider => new RpcEventLineReader(
            provider.GetRequiredService<RpcLogGate>().For(RpcLogKind.UnreadableLine)));
        services.AddSingleton(provider => new RpcEventIntake(
            provider.GetRequiredService<RpcEventLineReader>(),
            new RpcIntakeLimits(provider.GetRequiredService<AgentSettings>().RpcEventBufferCapacity, ManagementBufferCapacity),
            provider.GetRequiredService<RpcLogGate>())
        {
            Trace = provider.GetService<IDiagnosticTrace>(),
        });
        services.AddSingleton<IRpcConnectionSource>(provider => provider.GetRequiredService<RpcEventIntake>());
        services.AddSingleton(provider => new RpcRuntimeStatus(
            provider.GetRequiredService<RpcApplyTracker>(),
            provider.GetRequiredKeyedService<RuntimeCounters>(Key),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(provider => new RpcEventStages
        {
            AgentId = provider.GetRequiredService<AgentSettings>().AgentId,
            Throttle = provider.GetRequiredKeyedService<EventThrottle>(Key),
            Reports = provider.GetRequiredService<IRpcReportHandler>(),
            HashWatch = provider.GetRequiredKeyedService<RulesetHashWatch>(Key),
            Status = provider.GetRequiredService<RpcRuntimeStatus>(),
            Counters = provider.GetRequiredKeyedService<RuntimeCounters>(Key),
            Log = provider.GetRequiredService<IAgentLog>(),
            CounterLog = provider.GetRequiredService<RpcLogGate>().For(RpcLogKind.DllCounters),
        });
        services.AddSingleton<RpcEventProducer>();
    }

    // 파이프는 서버를 돌릴 때 만들어진다. 등록만으로는 이름 있는 객체가 생기지 않는다.
    private static void AddPipes(IServiceCollection services)
    {
        services.AddSingleton<IRpcPipePort>(_ => new NamedPipeRpcPort(ChannelProfiles.RpcProduction));
        services.AddSingleton(provider => new RpcPipeServerOptions
        {
            Profile = ChannelProfiles.RpcProduction,
            MaxInstances = provider.GetRequiredService<AgentSettings>().RpcPipeMaxInstances,
            Clock = provider.GetRequiredService<TimeProvider>(),
            Log = provider.GetRequiredService<RpcLogGate>().For(RpcLogKind.ConnectionPid),
            CapacityLog = provider.GetRequiredService<IAgentLog>(),
        });
        services.AddSingleton<RpcPipeServers>();
    }
}
