using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Infrastructure.PlatformFilters;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// Windows 내장 RPC 필터의 Core 객체와 운영 어댑터를 등록한다. 어댑터는 만들 때 Windows를 부르거나 감시를 시작하지 않는다.
/// 호출하는 쪽이 ExecutionEnvironment, AgentSettings, IAgentLog, TimeProvider, StatusReasons, 규칙 검증·정규화 포트를 먼저 등록해야 한다.
/// </summary>
public static class PlatformFilterWiring
{
    public static void AddPlatformFilters(IServiceCollection services)
    {
        AddAdapters(services);
        services.AddSingleton<PlatformFilterReporter>();
        services.AddSingleton<PlatformFilterDocumentLoader>();
        services.AddSingleton<PlatformFilterApplier>();
        services.AddSingleton<PlatformFilterChangeProcessor>();
        services.TryAddSingleton<IPlatformFilterReprocessor, PlatformFilterReprocessor>();
        services.AddSingleton<PlatformFilterWorker>();
        services.AddSingleton<PlatformFilterService>();
    }

    /// <summary>명령(<c>filters</c>)도 같은 엔진 어댑터를 쓴다.</summary>
    public static void AddEngine(IServiceCollection services) =>
        services.AddSingleton<IPlatformFilterEngine, WindowsPlatformFilterEngine>();

    private static void AddAdapters(IServiceCollection services)
    {
        AddEngine(services);
        services.AddSingleton<IAuditPolicyReader, WindowsAuditPolicyReader>();
        services.AddSingleton<IPlatformFilterWatcher, PlatformFilterFileWatcher>();
        services.AddSingleton<IPlatformFilterFile, PlatformFilterFileReader>();
    }
}
