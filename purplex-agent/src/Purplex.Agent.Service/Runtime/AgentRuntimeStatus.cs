using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 보호 시작·해제 이벤트에 붙일 상태(BR-85). 규칙 수는 마지막으로 확인된 문서에서, 가동 시간은 만든 시각에서 구한다.
/// 처리 수와 차단 수를 세는 곳은 2b에서 호스트 시작 경로와 함께 연결하므로 지금은 0이다.
/// </summary>
public sealed class AgentRuntimeStatus : IRuntimeStatusSource
{
    private readonly ApplyTracker _tracker;
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _startedAt;

    public AgentRuntimeStatus(ApplyTracker tracker, TimeProvider clock)
    {
        _tracker = tracker;
        _clock = clock;
        _startedAt = clock.GetUtcNow();
    }

    public StatusAttachment Current() =>
        new(_tracker.LastApplied?.RuleCount ?? 0, (long)(_clock.GetUtcNow() - _startedAt).TotalSeconds, 0, 0);
}
