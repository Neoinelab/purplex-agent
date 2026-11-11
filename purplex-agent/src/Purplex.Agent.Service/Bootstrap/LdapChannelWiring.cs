using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Infrastructure.Accounts;
using Purplex.Agent.Infrastructure.Events;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// LDAP 통로(규칙 적용 경로와 이벤트 경로)의 구성 요소를 등록한다. 시작 경로의 연결은 <see cref="LdapProtectionWiring"/>이 맡는다.
/// 등록만으로는 공유 메모리와 파이프가 생기지 않는다. 공유 메모리는 첫 쓰기 때 열리고 파이프는 서버를 돌릴 때 만들어진다.
/// 호출하는 쪽이 <see cref="ExecutionEnvironment"/>, <see cref="AgentSettings"/>, <see cref="IAgentLog"/>를 먼저 등록해야 한다.
/// </summary>
public static class LdapChannelWiring
{
    private const string HistoryFileName = "rule-apply-history.json";
    private const string RecentEventsFileName = "recent-events.jsonl";
    private const int ManagementBufferCapacity = 1024;

    public static void AddLdapChannels(IServiceCollection services, IHookOffsetsSource offsets, IEventTransport transport)
    {
        services.AddSingleton(offsets);
        AddLdapChannels(services, transport);
    }

    /// <summary>함수 위치 포트는 호출하는 쪽이 따로 등록한다(<see cref="LdapProtectionWiring.AddHookOffsets"/>).</summary>
    public static void AddLdapChannels(IServiceCollection services, IEventTransport transport)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(transport);
        AddRuleDocumentPath(services);
        AddRuleFiles(services);
        AddApplyPath(services);
        AddEventPath(services);
    }

    private static void AddRuleDocumentPath(IServiceCollection services)
    {
        services.AddSingleton(provider => new NativeRuleDocumentValidator(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
        services.AddSingleton<IRuleDocumentValidator>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.AddSingleton<IRuleNormalizer>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.AddSingleton<IHookConfigBuilder>(provider => new NativeHookConfigBuilder(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
        services.AddSingleton<ISidResolver, WindowsSidResolver>();
        services.AddSingleton<RuleNormalizationPipeline>();
        services.AddSingleton(provider => new HookDocumentOptions
        {
            Offsets = provider.GetRequiredService<IHookOffsetsSource>(),
            ProgramDataDirectory = provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory,
        });
        services.AddSingleton<HookDocumentFactory>();
    }

    private static void AddRuleFiles(IServiceCollection services)
    {
        services.AddSingleton<IRuleFileSystem, PhysicalRuleFileSystem>();
        services.AddSingleton(provider => new RuleFileStore(
            provider.GetRequiredService<AgentSettings>().LdapRulesPath,
            provider.GetRequiredService<IRuleFileSystem>()));
        services.AddSingleton<IStartupRuleFiles>(provider => provider.GetRequiredService<RuleFileStore>());
        services.AddSingleton<IRuleFileReader>(provider => provider.GetRequiredService<RuleFileStore>());
        services.AddSingleton(provider => new RuleApplyHistoryStore(
            Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, HistoryFileName),
            provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<ApplyFileTargets>();
        services.AddSingleton<StartupRuleSelector>();
    }

    private static void AddApplyPath(IServiceCollection services)
    {
        services.AddSingleton<StatusReasons>();
        services.AddSingleton<RuleFileBaseline>();
        services.AddSingleton(ChannelProfiles.LdapProduction);
        services.AddSingleton(provider => ToSlotSettings(provider.GetRequiredService<AgentSettings>()));
        services.AddSingleton<LazySharedRuleWriter>();
        services.AddSingleton<ISharedRuleWriter>(provider => provider.GetRequiredService<LazySharedRuleWriter>());
        services.AddSingleton<RulesetHashWatch>();
        services.AddSingleton<IApplyEffects, ApplyEffects>();
        services.AddSingleton(provider => new ApplyTrackerOptions
        {
            Reasons = provider.GetRequiredService<StatusReasons>(),
            Clock = provider.GetRequiredService<TimeProvider>(),
            ReportTimeout = TimeSpan.FromSeconds(provider.GetRequiredService<AgentSettings>().LdapRuleApplyTimeoutSec),
            Baseline = provider.GetRequiredService<RuleFileBaseline>(),
        });
        services.AddSingleton<ApplyTracker>();
        services.AddSingleton<IHookDocumentSink>(provider => provider.GetRequiredService<ApplyTracker>());
        services.AddSingleton<IApplyReportHandler>(provider => provider.GetRequiredService<ApplyTracker>());
        services.AddSingleton<RuleApplier>();
        services.AddSingleton<IRuleApplier>(provider => provider.GetRequiredService<RuleApplier>());
        services.AddSingleton(provider => new RuleChangeOptions
        {
            Clock = provider.GetRequiredService<TimeProvider>(),
            Reasons = provider.GetRequiredService<StatusReasons>(),
            Log = provider.GetRequiredService<IAgentLog>(),
            Baseline = provider.GetRequiredService<RuleFileBaseline>(),
        });
        services.AddSingleton<RuleChangeProcessor>();
    }

    private static void AddEventPath(IServiceCollection services)
    {
        services.AddSingleton<LdapEventLineReader>();
        services.AddSingleton(provider => new ReceiveBuffer(
            provider.GetRequiredService<AgentSettings>().PipeEventBufferCapacity, provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton(provider => new ManagementBuffer(ManagementBufferCapacity, provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<EventIntake>();
        services.AddSingleton(provider => new EventMemoryQueue(provider.GetRequiredService<AgentSettings>().MaxQueueItems));
        services.AddSingleton(provider => new EventThrottle(
            provider.GetRequiredService<AgentSettings>().MaxEventsPerSecond,
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<RuntimeCounters>();
        services.AddSingleton<IRuntimeStatusSource, AgentRuntimeStatus>();
        services.AddSingleton(provider => new EventTailFile(
            Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, RecentEventsFileName),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<IRecentEventSink>(provider => provider.GetRequiredService<EventTailFile>());
        services.AddSingleton(provider => new EventStages
        {
            AgentId = provider.GetRequiredService<AgentSettings>().AgentId,
            Throttle = provider.GetRequiredService<EventThrottle>(),
            Reports = provider.GetRequiredService<IApplyReportHandler>(),
            HashWatch = provider.GetRequiredService<RulesetHashWatch>(),
            Status = provider.GetRequiredService<IRuntimeStatusSource>(),
            RecentEvents = provider.GetRequiredService<IRecentEventSink>(),
            Counters = provider.GetRequiredService<RuntimeCounters>(),
            Protection = provider.GetService<IProtectionEventSink>(),
            Log = provider.GetRequiredService<IAgentLog>(),
        });
        services.AddSingleton<EventProducer>();
        services.AddSingleton<EventConsumer>();
    }

    private static SharedRuleSlotSettings ToSlotSettings(AgentSettings settings) =>
        new(settings.RuleCheckIntervalSec, settings.NativeEventQueueMaxLines);
}
