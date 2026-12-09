using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Accounts;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// LDAP·RPC 통로가 함께 쓰는 구성 요소를 등록한다(시계, 전송 창구, 규칙 정규화, 규칙 파일 시스템, 상태 사유, 메모리 큐, 공용 consumer).
/// 안전 잠금이 어느 보호든 하나라도 허락한 호스트에서만 부른다. 호출하는 쪽이 <see cref="ExecutionEnvironment"/>, <see cref="AgentSettings"/>, <see cref="IAgentLog"/>를 먼저 등록해야 한다.
/// </summary>
public static class SharedChannelWiring
{
    public static void AddSharedChannels(IServiceCollection services, IEventTransport transport)
    {
        services.AddSingleton(transport);
        AddSharedChannels(services);
    }

    /// <summary>전송 창구 없이 공용 부품만 등록한다. 서비스 조립은 Collector 전송 창구를 따로 등록한다(COLL-001 BR-77).</summary>
    public static void AddSharedChannels(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        // 안전 잠금이 거절하며 이미 만든 상태 사유 모음이 있으면 그것을 이어 쓴다.
        services.TryAddSingleton<StatusReasons>();
        services.TryAddSingleton<PublishedRuleLedger>();
        services.TryAddSingleton<LsassInjectionJournal>();
        services.AddSingleton(provider => new PathServices(
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>(),
            provider.GetRequiredService<StatusReasons>())
        {
            Journal = provider.GetRequiredService<LsassInjectionJournal>(),
        });
        AddRuleDocumentPath(services);
        services.AddSingleton<IRuleFileSystem, PhysicalRuleFileSystem>();
        AddEventQueue(services);
    }

    private static void AddRuleDocumentPath(IServiceCollection services)
    {
        services.AddSingleton(provider => new NativeRuleDocumentValidator(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
        services.AddSingleton<IRuleDocumentValidator>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.AddSingleton<IRuleNormalizer>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.AddSingleton<ISidResolver, WindowsSidResolver>();
        services.AddSingleton<RuleNormalizationPipeline>();
    }

    private static void AddEventQueue(IServiceCollection services)
    {
        services.AddSingleton(provider => new EventMemoryQueue(provider.GetRequiredService<AgentSettings>().MaxQueueItems));
        services.AddSingleton(provider => new EventConsumerReporting(provider.GetRequiredService<IAgentLog>(), provider.GetRequiredService<TimeProvider>()));
        // 생성자가 둘(큐만, 큐와 WAL)이라 컨테이너가 고르지 못한다. 여기서는 큐만 쓰는 쪽이고, Collector 전송 창구를 쓰는 서비스 조립이 WAL 쪽으로 바꾼다(PIPE-001 BR-32).
        services.AddSingleton(provider => new EventConsumer(
            provider.GetRequiredService<EventMemoryQueue>(),
            provider.GetRequiredService<IEventTransport>(),
            provider.GetRequiredService<EventConsumerReporting>()));
        services.AddSingleton<ISharedConsumer, SharedEventConsumer>();
    }
}
