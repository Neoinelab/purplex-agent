using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Service.Commands;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>실행 단계(명령 실행, 호스트 실행)를 등록하는 유일한 곳. 단계 클래스는 여기서만 만들어진다.</summary>
public static class StageWiring
{
    public static void AddRunStages(IServiceCollection services)
    {
        services.AddSingleton<AgentLogOpener>();
        services.AddSingleton<AgentHostFactory>();
        services.AddSingleton<InjectionCommand>();
        services.AddSingleton<PlatformFilterCommand>();
        services.AddSingleton<StatusCommand>();
        services.AddSingleton<OffsetsCommand>();
        services.AddSingleton<CommandRunner>();
        services.AddSingleton<HostRunner>();
    }
}
