using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Startup;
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
    internal const string HistoryFileName = "rule-apply-history.json";
    private const string RecentEventsFileName = "recent-events.jsonl";
    private const int ManagementBufferCapacity = 1024;

    public static void AddLdapChannels(IServiceCollection services, IHookOffsetsSource offsets, IEventTransport transport)
    {
        services.AddSingleton(offsets);
        AddLdapChannels(services, transport);
    }

    /// <summary>공용 부품과 LDAP 전용 부품을 함께 등록한다. 함수 위치 포트는 호출하는 쪽이 따로 등록한다(<see cref="LdapProtectionWiring.AddHookOffsets"/>).</summary>
    public static void AddLdapChannels(IServiceCollection services, IEventTransport transport)
    {
        SharedChannelWiring.AddSharedChannels(services, transport);
        AddLdapOnlyChannels(services);
    }

    /// <summary>LDAP 전용 부품만 등록한다. 공용 부품(<see cref="SharedChannelWiring"/>)을 먼저 등록해야 한다.</summary>
    public static void AddLdapOnlyChannels(IServiceCollection services)
    {
        AddHookDocumentPath(services);
        AddRuleFiles(services);
        AddApplyPath(services);
        AddEventPath(services);
    }

    private static void AddHookDocumentPath(IServiceCollection services)
    {
        services.AddSingleton<IHookConfigBuilder>(provider => new NativeHookConfigBuilder(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
        services.AddSingleton(provider => new UserSidUpdates(provider.GetRequiredService<TimeProvider>(),
            TimeSpan.FromSeconds(provider.GetRequiredService<AgentSettings>().SidRefreshIntervalSec)));
        services.AddSingleton(provider => new HookDocumentOptions
        {
            UserSids = provider.GetRequiredService<UserSidUpdates>(),
            Offsets = provider.GetRequiredService<IHookOffsetsSource>(),
            ProgramDataDirectory = provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory,
        });
        services.AddSingleton(provider => new GroupSidMemory(provider.GetRequiredService<ISidResolver>(), new GroupSidMemoryOptions
        {
            Reasons = provider.GetRequiredService<StatusReasons>(),
            Log = provider.GetRequiredService<IAgentLog>(),
            Clock = provider.GetRequiredService<TimeProvider>(),
        }));
        // LDAP 문서만 그룹 SID를 기억한다. RPC가 함께 쓰는 정규화 경로는 OS 조회 그대로다(AGT-002 BR-2).
        services.AddSingleton(provider => new HookDocumentFactory(
            provider.GetRequiredService<RuleNormalizationPipeline>().Using(provider.GetRequiredService<GroupSidMemory>()),
            provider.GetRequiredService<IHookConfigBuilder>(),
            provider.GetRequiredService<HookDocumentOptions>()));
    }

    private static void AddRuleFiles(IServiceCollection services)
    {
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
        services.AddSingleton<RuleFileBaseline>();
        services.AddSingleton(ChannelProfiles.LdapProduction);
        services.AddSingleton(provider => ToSlotSettings(provider.GetRequiredService<AgentSettings>()) with { DebugLogging = DebugMode.Of(provider) });
        services.AddSingleton<LazySharedRuleWriter>();
        services.AddSingleton<ISharedRuleWriter>(provider => provider.GetRequiredService<LazySharedRuleWriter>());
        services.AddSingleton<IHookDebugTarget>(provider => provider.GetRequiredService<LazySharedRuleWriter>());
        services.AddSingleton<RulesetHashWatch>();
        services.AddSingleton<IApplyEffects, ApplyEffects>();
        services.AddSingleton(provider => new ApplyTrackerOptions
        {
            Reasons = provider.GetRequiredService<StatusReasons>(),
            Clock = provider.GetRequiredService<TimeProvider>(),
            ReportTimeout = TimeSpan.FromSeconds(provider.GetRequiredService<AgentSettings>().LdapRuleApplyTimeoutSec),
            Baseline = provider.GetRequiredService<RuleFileBaseline>(),
            Ledger = provider.GetRequiredService<PublishedRuleLedger>(),
            NotApplied = provider.GetRequiredService<RuleApplyHistoryStore>(),
            Journal = provider.GetRequiredService<LsassInjectionJournal>(),
            GroupSids = provider.GetRequiredService<GroupSidMemory>(),
            UserSids = provider.GetRequiredService<UserSidUpdates>(),
        });
        services.AddSingleton<ApplyTracker>();
        services.AddSingleton(provider => new GroupSidRefresher(
            provider.GetRequiredService<ApplyTracker>(),
            provider.GetRequiredService<HookDocumentFactory>(),
            new GroupSidRefreshOptions
            {
                UserSids = provider.GetRequiredService<UserSidUpdates>(),
                UserSidPublisher = provider.GetRequiredService<IUserSidRetryPublisher>(),
                Memory = provider.GetRequiredService<GroupSidMemory>(),
                Clock = provider.GetRequiredService<TimeProvider>(),
                Log = provider.GetRequiredService<IAgentLog>(),
                Interval = TimeSpan.FromSeconds(provider.GetRequiredService<AgentSettings>().SidRefreshIntervalSec),
            }));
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
        services.AddSingleton(provider => new EventThrottle(
            provider.GetRequiredService<AgentSettings>().MaxEventsPerSecond,
            provider.GetRequiredService<TimeProvider>()));
        // 마지막 처리 시각(lastEventAt)을 재려면 시계를 받는 생성자를 써야 한다.
        services.AddSingleton(provider => new RuntimeCounters(provider.GetRequiredService<TimeProvider>()));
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
            EventLog = provider.GetService<IEventLogSink>(),
            Enrichment = provider.GetService<DirectoryEnricher>(),
            Log = provider.GetRequiredService<IAgentLog>(),
        });
        services.AddSingleton<EventProducer>();
    }

    private static SharedRuleSlotSettings ToSlotSettings(AgentSettings settings) =>
        new(settings.RuleCheckIntervalSec, settings.NativeEventQueueMaxLines, settings.DllCounterReportIntervalSec);
}
