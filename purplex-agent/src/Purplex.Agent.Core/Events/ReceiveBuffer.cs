using System.Globalization;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>LDAP 이벤트용 수신 버퍼(BR-80). 가득 참 규칙은 RPC와 같은 <see cref="BoundedEventBuffer{TEntry}"/>가 가지고, 여기서는 전이 로그만 남긴다.</summary>
public sealed class ReceiveBuffer : IQueueFullSource
{
    private readonly BoundedEventBuffer<LdapEventEntry> _inner;
    private readonly int _capacity;
    private readonly IAgentLog? _log;

    public ReceiveBuffer(int capacity)
    {
        _inner = new BoundedEventBuffer<LdapEventEntry>(capacity);
        _capacity = capacity;
    }

    /// <summary>가득 참이 켜지고 꺼질 때 한 번씩 로그를 남긴다.</summary>
    public ReceiveBuffer(int capacity, IAgentLog log)
        : this(capacity)
    {
        _log = log;
    }

    public int Count => _inner.Count;

    public long DroppedCount => _inner.DroppedCount;

    public bool QueueFull => _inner.QueueFull;

    public long FullCount => _inner.FullCount;

    public bool TryAdd(LdapEventEntry entry)
    {
        var added = _inner.TryAddTracked(entry, out var transition);
        LogTransition(transition);
        return added;
    }

    public bool TryTake(out LdapEventEntry? entry)
    {
        var taken = _inner.TryTakeTracked(out entry, out var transition);
        LogTransition(transition);
        return taken;
    }

    private void LogTransition(BufferTransition transition)
    {
        if (_log is null)
        {
            return;
        }

        switch (transition.Kind)
        {
            case BufferTransitionKind.BecameFull:
                _log.Warning(string.Create(
                    CultureInfo.InvariantCulture,
                    $"이벤트 수신 버퍼가 가득 차 새 이벤트를 버립니다 (상한 {_capacity}개)"));
                break;
            case BufferTransitionKind.Recovered:
                _log.Information(string.Create(
                    CultureInfo.InvariantCulture,
                    $"이벤트 수신 버퍼가 다시 이벤트를 받습니다 (가득 찬 동안 버린 이벤트 {transition.DroppedWhileFull}개)"));
                break;
            default:
                break;
        }
    }
}
