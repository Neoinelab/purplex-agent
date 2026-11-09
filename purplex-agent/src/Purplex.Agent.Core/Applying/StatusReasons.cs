namespace Purplex.Agent.Core.Applying;

/// <summary>상태 사유 모음. 여러 스레드가 쓰므로 잠금으로 보호한다.</summary>
public sealed class StatusReasons
{
    private readonly object _gate = new();
    private readonly SortedDictionary<StatusReasonSlot, string> _reasons = [];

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
            _reasons[slot] = reason;
        }
    }

    public void Clear(StatusReasonSlot slot)
    {
        lock (_gate)
        {
            _reasons.Remove(slot);
        }
    }

    public string? Get(StatusReasonSlot slot)
    {
        lock (_gate)
        {
            return _reasons.TryGetValue(slot, out var reason) ? reason : null;
        }
    }
}
