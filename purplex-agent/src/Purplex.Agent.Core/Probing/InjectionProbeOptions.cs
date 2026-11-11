using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Probing;

/// <summary>조사 작업이 쓰는 값과 협력자.</summary>
public sealed record InjectionProbeOptions
{
    public required ProtectionMode Mode { get; init; }

    /// <summary>초 단위 주기. 1 미만이면 조사를 끈 것이다.</summary>
    public required int IntervalSec { get; init; }

    public required InjectionScanner Scanner { get; init; }

    public required ProbeOutcomeRecorder Recorder { get; init; }

    public required TimeProvider Clock { get; init; }
}
