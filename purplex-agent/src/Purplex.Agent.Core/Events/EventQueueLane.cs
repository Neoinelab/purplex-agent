using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Events;

/// <summary>채널 하나의 메모리 큐. 보내기 작업이 빈 큐에서 잠들었다가 깨도록 대기 신호를 함께 둔다.</summary>
internal sealed class EventQueueLane
{
    private readonly object _gate = new();
    private readonly LinkedList<NormalizedEvent> _items = new();
    private readonly int _capacity;
    private TaskCompletionSource? _waiter;

    public EventQueueLane(int capacity)
    {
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

    /// <summary>자리가 없으면 넣지 않고 false다.</summary>
    public bool TryAdd(NormalizedEvent item)
    {
        lock (_gate)
        {
            if (_items.Count >= _capacity)
            {
                return false;
            }

            _items.AddLast(item);
            SignalLocked();
            return true;
        }
    }

    public void ReturnToFront(NormalizedEvent item)
    {
        lock (_gate)
        {
            _items.AddFirst(item);
            SignalLocked();
        }
    }

    public bool TryTake([NotNullWhen(true)] out NormalizedEvent? item)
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
