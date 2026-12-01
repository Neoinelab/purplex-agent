namespace Purplex.Agent.Core.Events;

/// <summary>
/// 파이프 읽기와 처리 사이의 버퍼(LDAP-001 BR-80, RPC-001 BR-41). 가득 차면 새 이벤트를 버려 파이프 읽기가 멈추지 않게 한다.
/// 적재량이 용량의 90% 아래로 내려가야 가득 참 표시를 끈다. 경계에서 켜짐과 꺼짐이 번갈지 않게 하려는 것이다.
/// </summary>
public sealed class BoundedEventBuffer<TEntry>
    where TEntry : class
{
    private readonly object _gate = new();
    private readonly Queue<TEntry> _items = new();
    private readonly int _capacity;
    private long _droppedCount;
    private long _droppedBeforeFull;
    private long _fullCount;
    private bool _queueFull;

    public BoundedEventBuffer(int capacity)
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

    /// <summary>가득 참이 켜진 횟수. 상태 판정이 두 판정 사이에 잠깐 가득 찼던 일도 보게 한다(HEALTH-001 BR-12).</summary>
    public long FullCount
    {
        get
        {
            lock (_gate)
            {
                return _fullCount;
            }
        }
    }

    public bool QueueFull
    {
        get
        {
            lock (_gate)
            {
                return _queueFull;
            }
        }
    }

    public bool TryAdd(TEntry entry) => TryAddTracked(entry, out _);

    public bool TryTake(out TEntry? entry) => TryTakeTracked(out entry, out _);

    internal bool TryAddTracked(TEntry entry, out BufferTransition transition)
    {
        lock (_gate)
        {
            transition = BufferTransition.None;
            if (_items.Count >= _capacity)
            {
                if (!_queueFull)
                {
                    _queueFull = true;
                    _fullCount++;
                    _droppedBeforeFull = _droppedCount;
                    transition = new BufferTransition(BufferTransitionKind.BecameFull, 0);
                }

                _droppedCount++;
                return false;
            }

            _items.Enqueue(entry);
            return true;
        }
    }

    internal bool TryTakeTracked(out TEntry? entry, out BufferTransition transition)
    {
        lock (_gate)
        {
            transition = BufferTransition.None;
            var taken = _items.TryDequeue(out entry);
            if (_queueFull && (long)_items.Count * 10 < (long)_capacity * 9)
            {
                _queueFull = false;
                transition = new BufferTransition(BufferTransitionKind.Recovered, _droppedCount - _droppedBeforeFull);
            }

            return taken;
        }
    }
}
