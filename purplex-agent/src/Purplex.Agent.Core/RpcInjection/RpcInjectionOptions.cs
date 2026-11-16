using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>후보 발견과 시도의 경계 및 운영 값을 명시한다.</summary>
public sealed record RpcInjectionOptions
{
    public required IProcessInfoPort Processes { get; init; }

    public required IProcessCreationSource Notifications { get; init; }

    public required IRpcInjectionReadiness Readiness { get; init; }

    public required IInjectionAttempt Attempt { get; init; }

    public required ScanTarget Target { get; init; }

    public required string DllPath { get; init; }

    public required string CriticalImagePath { get; init; }

    public required TimeProvider Clock { get; init; }

    public required IAgentLog Log { get; init; }

    public LsassInjectionCoordinator? CriticalCoordinator { get; init; }

    public InjectionProbeJob? Probe { get; init; }
}
