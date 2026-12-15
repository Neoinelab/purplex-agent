using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>DLL에 알리는 debug 모드는 에이전트의 지금 로그 수준이 Debug인지다(DIAG-001).</summary>
internal static class DebugMode
{
    public static Func<bool> Of(IServiceProvider provider) =>
        () => provider.GetService<ILogLevelControl>()?.Current == AgentLogLevel.Debug;
}
