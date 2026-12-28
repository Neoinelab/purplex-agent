using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 처리를 마친 이벤트의 메모리 큐(BR-87). 가득 차면 새로 들어온 이벤트를 <see cref="Overflow"/>로 넘기고, 넘길 곳이 없으면 버린다.
/// 먼저 받은 이벤트는 밀어내지 않고, 넣는 쪽은 기다리지 않는다.
/// consumer가 빈 큐에서 잠들었다가 깨도록 대기 신호를 함께 둔다.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "LDAP-001 테스트 계약이 정한 이름이다. 컬렉션 인터페이스는 구현하지 않는다.")]
public sealed class EventMemoryQueue
{
    private readonly object _gate = new();
    private readonly LinkedList<NormalizedEvent> _items = new();
    private readonly int _capacity;
    private long _droppedCount;
    private TaskCompletionSource? _waiter;

    public EventMemoryQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>가득 찼을 때 새 이벤트를 받을 곳(채널별 WAL). 받은 쪽이 못 담은 수를 스스로 세므로 여기서는 세지 않는다.</summary>
    public Action<NormalizedEvent>? Overflow { get; init; }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    public long DroppedCount
    {
        get
        {
            lock (_gate)
            {
                return _droppedCount;
            }
        }
    }

    public void Enqueue(NormalizedEvent item)
    {
        lock (_gate)
        {
            if (_items.Count < _capacity)
            {
                _items.AddLast(item);
                SignalLocked();
                return;
            }

            if (Overflow is null)
            {
                _droppedCount++;
                return;
            }
        }

        // WAL의 잠금을 이 잠금 안에서 잡지 않으려고 밖에서 넘긴다.
        Overflow(item);
    }

    /// <summary>꺼냈지만 보내지도 보관하지도 못한 이벤트를 맨 앞에 되돌린다. 그사이 큐가 찼어도 하나를 더 담는다.</summary>
    public void ReturnToFront(NormalizedEvent item)
    {
        lock (_gate)
        {
            _items.AddFirst(item);
            SignalLocked();
        }
    }

    public bool TryDequeue(out NormalizedEvent? item)
    {
        lock (_gate)
        {
            item = _items.First?.Value;
            if (item is null)
            {
                return false;
            }

            _items.RemoveFirst();
            return true;
        }
    }

    public IReadOnlyList<NormalizedEvent> Snapshot()
    {
        lock (_gate)
        {
            return [.. _items];
        }
    }

    /// <summary>채널별 대기 수. 상태 판정이 주기마다 부르므로 복사 없이 잠금 안에서 센다.</summary>
    public int CountFor(EventOrigin origin)
    {
        lock (_gate)
        {
            var count = 0;
            foreach (var item in _items)
            {
                if (item.Origin == origin)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>큐에 이벤트가 생길 때까지 기다린다. 이미 있으면 바로 끝난다.</summary>
    public Task WaitForItemAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_items.Count > 0)
            {
                return Task.CompletedTask;
            }

            _waiter ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _waiter.Task.WaitAsync(cancellationToken);
        }
    }

    private void SignalLocked()
    {
        _waiter?.TrySetResult();
        _waiter = null;
    }
}
