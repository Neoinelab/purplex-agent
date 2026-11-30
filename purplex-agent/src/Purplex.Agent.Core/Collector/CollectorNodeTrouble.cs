namespace Purplex.Agent.Core.Collector;

/// <summary>노드 쉬는 시간의 시작값과 상한(초). 포털 재연결 키 ReconnectInitialDelaySec·ReconnectMaxDelaySec를 쓴다(COLL-001 BR-46).</summary>
internal readonly record struct CollectorPauseRule(int InitialSec, int MaxSec)
{
    /// <summary>n번째 연속 실패 뒤의 쉬는 시간: 시작값 × 2^(n-1), 상한까지.</summary>
    public TimeSpan After(int failures)
    {
        var seconds = InitialSec * Math.Pow(2, Math.Max(failures - 1, 0));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxSec));
    }
}

/// <summary>실패 중인 노드 하나의 기록: 연달아 실패한 수, 마지막 원인, 다시 고를 수 있는 시각.</summary>
internal sealed record CollectorNodeTrouble(int Failures, string Cause, DateTimeOffset PausedUntil);
