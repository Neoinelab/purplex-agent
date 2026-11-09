using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 보호 시작·해제 이벤트에 붙일 상태(BR-85, LDAP-002 BR-63·64). 규칙 수는 마지막 적용 문서, 없으면 대기 문서에서 구한다.
/// DLL이 protection_added 다음에 config_updated를 보내므로 대기 문서를 보지 않으면 첫 보고의 규칙 수가 0이 된다.
/// </summary>
public sealed class AgentRuntimeStatus : IRuntimeStatusSource
{
    private readonly ApplyTracker _tracker;
    private readonly RuntimeCounters _counters;
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _startedAt;

    public AgentRuntimeStatus(ApplyTracker tracker, RuntimeCounters counters, TimeProvider clock)
    {
        _tracker = tracker;
        _counters = counters;
        _clock = clock;
        _startedAt = clock.GetUtcNow();
    }

    public StatusAttachment Current()
    {
        var ruleCount = _tracker.LastApplied?.RuleCount ?? _tracker.Pending?.Document.RuleCount ?? 0;
        var uptime = (long)(_clock.GetUtcNow() - _startedAt).TotalSeconds;
        return new StatusAttachment(ruleCount, uptime, _counters.Processed, _counters.Blocked);
    }
}
