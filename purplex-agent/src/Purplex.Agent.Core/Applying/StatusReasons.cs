using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Applying;

/// <summary>상태 사유 모음. 여러 스레드가 쓰므로 잠금으로 보호한다. 사유가 바뀌면 로그를 남긴다(LDAP-002 BR-99).</summary>
public sealed class StatusReasons
{
    private const string SetPrefix = "상태 사유: ";
    private const string ClearPrefix = "상태 사유 해제: ";

    private readonly object _gate = new();
    private readonly SortedDictionary<StatusReasonSlot, string> _reasons = [];
    private readonly IAgentLog _log;

    public StatusReasons(IAgentLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
    }

    public IReadOnlyList<string> Current
    {
        get
        {
            lock (_gate)
            {
                return [.. _reasons.Values];
            }
        }
    }

    public void Set(StatusReasonSlot slot, string reason)
    {
        lock (_gate)
        {
            // 주기 처리가 같은 사유를 되풀이해 켜도 로그가 쌓이지 않게 같은 글자는 건너뛴다.
            if (_reasons.TryGetValue(slot, out var current) && string.Equals(current, reason, StringComparison.Ordinal))
            {
                return;
            }

            _reasons[slot] = reason;
        }

        // Phase 7 전까지 운영자가 사유를 볼 수 있는 곳은 로그뿐이다(PRD D-41).
        _log.Warning(SetPrefix + reason);
    }

    public void Clear(StatusReasonSlot slot)
    {
        string? removed;
        lock (_gate)
        {
            if (!_reasons.Remove(slot, out removed))
            {
                return;
            }
        }

        _log.Information(ClearPrefix + removed);
    }

    public string? Get(StatusReasonSlot slot)
    {
        lock (_gate)
        {
            return _reasons.TryGetValue(slot, out var reason) ? reason : null;
        }
    }
}
