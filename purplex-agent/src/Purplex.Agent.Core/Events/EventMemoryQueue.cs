using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 처리를 마친 이벤트의 메모리 큐(BR-87). 가득 차면 가장 오래된 이벤트를 버려 넣는 쪽이 기다리지 않게 한다.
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
            if (_items.Count >= _capacity)
            {
                _items.RemoveFirst();
                _droppedCount++;
            }

            _items.AddLast(item);
            _waiter?.TrySetResult();
            _waiter = null;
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
}
