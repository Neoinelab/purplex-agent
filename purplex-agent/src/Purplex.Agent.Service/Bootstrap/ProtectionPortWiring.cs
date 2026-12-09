using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Events;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Portal.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>시작 경로가 쓰는 운영 포트(규칙 파일 감시, 파이프 서버, 주기 처리)와 이벤트 쪽 덧붙임의 등록. <see cref="LdapProtectionWiring"/>이 부른다.</summary>
internal static class ProtectionPortWiring
{
    public static void AddPorts(IServiceCollection services)
    {
        services.AddSingleton<IRuleWatcher>(provider => new RuleFileWatchStarter(
            provider.GetRequiredService<AgentSettings>().LdapRulesPath,
            provider.GetRequiredService<RuleChangeProcessor>()));
        services.AddSingleton<IEventPipePort>(provider => new NamedPipeEventPort(provider.GetRequiredService<ChannelProfile>()));
        services.AddSingleton<PipeEventObserver>();
        services.AddSingleton<IPipeServerObserver, RelayingPipeObserver>();
        services.AddSingleton<EventPipeServer>();
        services.AddSingleton<IPipeStarter, PipeServerStarter>();
        services.AddSingleton<IBackgroundWork, PeriodicBackgroundWork>();
        services.AddSingleton<GroupSidRefreshWork>();
    }

    /// <summary>처리 결과 로그, 보호 알림을 받는 곳(producer가 <c>EventStages.Protection</c>으로 부름, BR-65), 주기 처리 항목(BR-62)을 더한다. 앞서 등록된 같은 종류는 뒤의 등록이 이긴다.</summary>
    public static void AddEventRuntime(IServiceCollection services)
    {
        services.AddSingleton<ApplyOutcomeLogger>();
        services.AddSingleton<ApplyOutcomeRelay>();
        services.AddSingleton<IApplyReportHandler, OutcomeLoggingReportHandler>();
        services.AddSingleton<IProtectionEventSink>(provider => provider.GetRequiredService<ProtectionWaiter>());
        services.AddSingleton(provider => new PeriodicWork(PeriodicItems(provider), provider.GetRequiredService<IAgentLog>()));
    }

    // 시간 초과로 정해진 결과를 로그로 남기고, 결과를 기다리는 포털 배포에도 전한다(PORTAL-002 BR-12).
    private static void CheckTimeout(ApplyTracker tracker, ApplyOutcomeLogger outcomes, ApplyOutcomeRelay relay)
    {
        var outcome = tracker.CheckTimeout();
        outcomes.Log(outcome);
        relay.Observed(null, outcome);
    }

    public static IHookDocumentSink CreateRecordingSink(IServiceProvider provider) => new BaselineRecordingSink(
        provider.GetRequiredService<IHookDocumentSink>(),
        provider.GetRequiredService<RuleFileBaseline>(),
        provider.GetRequiredService<StartupHandoff>());

    public static IPipeStarter CreateWorkStartingPipe(IServiceProvider provider) => new Hosting.WorkStartingPipe(
        provider.GetRequiredService<IPipeStarter>(),
        provider.GetRequiredService<IBackgroundWork>(),
        provider.GetRequiredService<ISharedConsumer>());

    private static List<PeriodicItem> PeriodicItems(IServiceProvider provider)
    {
        var producer = provider.GetRequiredService<EventProducer>();
        var tracker = provider.GetRequiredService<ApplyTracker>();
        var outcomes = provider.GetRequiredService<ApplyOutcomeLogger>();
        var processor = provider.GetRequiredService<RuleChangeProcessor>();
        var relay = provider.GetRequiredService<ApplyOutcomeRelay>();
        var turn = provider.GetRequiredService<RuleTurns>().Ldap;
        var tail = provider.GetRequiredService<EventTailFile>();
        var keeper = provider.GetRequiredService<LsassInjectionCoordinator>();
        // 여기서 만들어야 서비스 시작부터 다시 조회 주기를 잰다(AGT-002 BR-5).
        var sidRefresh = provider.GetRequiredService<GroupSidRefreshWork>();
        List<PeriodicItem> items =
        [
            new PeriodicItem("버퍼 처리", () => producer.ProcessAvailable()),
            new PeriodicItem("시간 초과 확인", () => CheckTimeout(tracker, outcomes, relay)),
            new PeriodicItem("규칙 변경", () => turn.RunWhenFree(processor.Poll)),
            new PeriodicItem("최근 이벤트 쓰기", tail.FlushIfDue),
            new PeriodicItem("표시 확인", keeper.Tick),
            new PeriodicItem("그룹 SID 다시 조회", sidRefresh.StartIfIdle),
        ];
        // WAL은 Collector 전송 창구를 쓰는 서비스 조립에만 있다(PIPE-001 BR-32).
        if (provider.GetService<WalBacklogCheck>() is { } backlog)
        {
            items.Add(new PeriodicItem("WAL 대기 사유", backlog.Tick));
        }

        return items;
    }
}
