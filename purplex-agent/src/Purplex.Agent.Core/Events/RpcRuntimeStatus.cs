using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// RPC 보호 시작·해제 이벤트에 붙일 상태(RPC-001 BR-39). 규칙 수는 현재 RPC 문서의 것이고,
/// 처리 수와 차단 수는 RPC 일반 이벤트만 센 값이다. 가동 시간은 이 객체를 만든 때부터 잰다.
/// </summary>
public sealed class RpcRuntimeStatus : IRuntimeStatusSource
{
    private readonly RpcApplyTracker _tracker;
    private readonly RuntimeCounters _counters;
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _startedAt;

    public RpcRuntimeStatus(RpcApplyTracker tracker, RuntimeCounters counters, TimeProvider clock)
    {
        _tracker = tracker;
        _counters = counters;
        _clock = clock;
        _startedAt = clock.GetUtcNow();
    }

    public StatusAttachment Current()
    {
        var uptime = (long)(_clock.GetUtcNow() - _startedAt).TotalSeconds;
        return new StatusAttachment(_tracker.Current?.RuleCount ?? 0, uptime, _counters.Processed, _counters.Blocked);
    }
}
