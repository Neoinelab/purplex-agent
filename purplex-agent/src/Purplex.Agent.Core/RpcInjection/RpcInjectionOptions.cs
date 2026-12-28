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

    /// <summary>동시에 처리하는 후보 수. 응답 없는 프로세스 하나가 30초 동안 뒤의 프로세스를 모두 막지 않게 한다.</summary>
    public int MaxConcurrentCandidates { get; init; } = 4;

    public LsassInjectionCoordinator? CriticalCoordinator { get; init; }

    public InjectionProbeJob? Probe { get; init; }

    /// <summary>적용 보고 처리·조사·조회와 함께 쓰는 시도 기록. 없으면 주입 작업만의 기록을 쓴다.</summary>
    public RpcAttemptLedger? Attempts { get; init; }

    /// <summary>주입할 수 없는 프로세스의 경고를 한 번만 남기는 곳. 조사와 함께 쓴다.</summary>
    public UninjectableProcessWarnings? Uninjectable { get; init; }
}
