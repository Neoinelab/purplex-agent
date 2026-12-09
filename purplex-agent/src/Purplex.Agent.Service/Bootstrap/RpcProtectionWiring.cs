using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Portal.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// RPC 보호 시작 경로(RPC-004)의 구성 요소를 등록한다. <see cref="RpcChannelWiring.AddRpcChannels"/> 다음에 부른다.
/// LDAP과 겹치는 포트(감시, 주기 처리, 변경 처리기, 기준 바이트)는 키 <see cref="RpcChannelWiring.ServiceKey"/>로 따로 등록해 LDAP 것과 섞이지 않게 한다.
/// 등록만으로는 파일 감시, 공유 메모리, 파이프가 생기지 않는다(BR-21).
/// </summary>
internal static class RpcProtectionWiring
{
    private const string Key = RpcChannelWiring.ServiceKey;
    private const string RpcLogPrefix = "RPC ";
    private const string BufferItem = "RPC 버퍼 처리";
    private const string RuleChangeItem = "RPC 규칙 변경";

    public static void AddRpcProtection(IServiceCollection services)
    {
        RpcInjectionWiring.AddRpcInjection(services);
        AddPorts(services);
        AddPeriodicWork(services);
        AddStartPath(services);
        AddPullFacts(services);
    }

    // 조회의 RPC 미적용 항목 재료. 보호 부품이 조립된 호스트에만 둔다.
    private static void AddPullFacts(IServiceCollection services)
    {
        services.AddSingleton<RpcChannelGap>();
        services.AddSingleton(provider => new RpcInjectionRecords(
            provider.GetRequiredService<InjectionProbeCache>(),
            provider.GetRequiredService<RpcAttemptLedger>())
        {
            ProbeOff = provider.GetRequiredService<AgentSettings>().RpcInjectionProbeIntervalSec <= 0,
        });
        services.AddSingleton<RpcNotInjectedReader>();
    }

    private static void AddPorts(IServiceCollection services)
    {
        services.AddKeyedSingleton<IRuleWatcher>(Key, (provider, _) => new RuleFileWatchStarter(
            provider.GetRequiredService<AgentSettings>().RpcRulesPath,
            provider.GetRequiredKeyedService<RuleChangeProcessor>(Key)));
        services.AddSingleton<IRpcPipeStarter, RpcPipeGroup>();
    }

    private static void AddPeriodicWork(IServiceCollection services)
    {
        services.AddKeyedSingleton(Key, (provider, _) => new PeriodicWork(RpcItems(provider), provider.GetRequiredService<IAgentLog>()));
        services.AddKeyedSingleton<IBackgroundWork>(Key, (provider, _) => new PeriodicBackgroundWork(
            provider.GetRequiredKeyedService<PeriodicWork>(Key),
            provider.GetRequiredService<TimeProvider>()));
    }

    private static void AddStartPath(IServiceCollection services)
    {
        services.TryAddTransient<BackgroundStartPath>();
        services.AddSingleton(provider => new RpcRuleChoice(
            new RuleWatchStart(provider.GetRequiredKeyedService<IRuleWatcher>(Key), provider.GetRequiredService<PathServices>(), RpcLogPrefix),
            provider.GetRequiredService<RpcStartupSelector>(),
            new StartupRejectionReporter(provider.GetRequiredService<IAgentLog>(), RpcLogPrefix)));
        services.AddSingleton(provider => new RpcFirstWrite(
            provider.GetRequiredService<RpcRuleApplier>(),
            provider.GetRequiredKeyedService<RuleFileBaseline>(Key),
            new RpcStartupRetry(provider.GetRequiredService<RpcApplyTracker>(), provider.GetRequiredService<TimeProvider>())));
        PortalRuleWiring.AddTurns(services);
        services.AddSingleton<RpcRuleStep>();
        services.AddSingleton(provider => new RpcWork(
            provider.GetRequiredKeyedService<IBackgroundWork>(Key),
            provider.GetRequiredService<ISharedConsumer>(),
            provider.GetRequiredService<RpcInjectionHost>()));
        services.AddSingleton<RpcWorkers>();
        services.AddKeyedSingleton(Key, (provider, _) => new StartPathFailureReporter(
            provider.GetRequiredService<PathServices>(), StartPathFailureProfile.Rpc));
        services.AddSingleton(provider => new RpcStartSequence(
            provider.GetRequiredService<RpcRuleStep>(),
            provider.GetRequiredService<RpcWorkers>(),
            provider.GetRequiredKeyedService<StartPathFailureReporter>(Key)));
        services.AddSingleton<RpcProtectionHost>();
        services.TryAddSingleton<ProtectionSupervisor>();
    }

    private static List<PeriodicItem> RpcItems(IServiceProvider provider)
    {
        var producer = provider.GetRequiredService<RpcEventProducer>();
        var processor = provider.GetRequiredKeyedService<RuleChangeProcessor>(Key);
        var firstWrite = provider.GetRequiredService<RpcFirstWrite>();
        var turn = provider.GetRequiredService<RuleTurns>().Rpc;
        var marker = provider.GetRequiredService<LsassInjectionCoordinator>();
        List<PeriodicItem> items =
        [
            new PeriodicItem(BufferItem, () => producer.ProcessAvailable()),
            new PeriodicItem(RuleChangeItem, () => turn.RunWhenFree(processor.Poll)),
            new PeriodicItem("RPC 첫 문서 재시도", firstWrite.RetryIfNeeded),
            new PeriodicItem("공용 표시 확인", marker.Tick),
        ];
        // WAL은 Collector 전송 창구를 쓰는 서비스 조립에만 있다(PIPE-001 BR-32).
        if (provider.GetService<WalBacklogCheck>() is { } backlog)
        {
            items.Add(new PeriodicItem("WAL 대기 사유", backlog.Tick));
        }

        return items;
    }
}
