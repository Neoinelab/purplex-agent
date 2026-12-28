using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>멈출 때 옮기기(BR-44 3단계·BR-45). 메모리 큐에서 옮긴 것과 그전부터 대기열에 있던 것을 따로 센다.</summary>
public sealed partial class EventWal
{
    private long _lostFromMemory;

    /// <summary>멈출 때 메모리 큐에서 옮긴 이벤트 가운데 잃은 수(L510의 잃음).</summary>
    internal long LostFromMemoryQueue
    {
        get
        {
            lock (_gate)
            {
                return _lostFromMemory;
            }
        }
    }

    /// <summary>멈출 때 쓰기 대기열에 넣는다. 취소된 전송(BR-8)처럼 메모리 큐에서 옮긴 것이 아닌 이벤트용이다. 대기열 크기를 넘어도 넣는다.</summary>
    public void EnqueueForShutdown(NormalizedEvent item)
    {
        lock (_gate)
        {
            AddLocked(item, fromMemoryQueue: false);
        }
    }

    /// <summary>멈출 때 메모리 큐에서 꺼낸 이벤트를 넣는다(BR-44 3단계). 대기열 크기를 넘어도 넣는다.</summary>
    internal void EnqueueFromMemoryQueue(NormalizedEvent item)
    {
        lock (_gate)
        {
            AddLocked(item, fromMemoryQueue: true);
        }
    }

    /// <summary>지금 쓰기 대기열에 있는 이벤트를 다 쓰거나 잃을 때까지 기다린다.</summary>
    public Task WaitWrittenAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (NothingToWriteLocked)
            {
                return Task.CompletedTask;
            }

            _drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _drained.Task.WaitAsync(cancellationToken);
        }
    }

    /// <summary>
    /// 멈출 때 시간 안에 쓰지 못한 이벤트를 잃음으로 센다(BR-45). 쓰는 중인 묶음의 결과는 버린다.
    /// 돌려주는 값은 메모리 큐에서 옮긴 것이 아닌, 그전부터 대기열에 있던 이벤트 가운데 잃은 수(L501)다.
    /// </summary>
    internal long Abandon()
    {
        lock (_gate)
        {
            ReturnDirectLocked();
            long all = _queue.Count + _inFlight;
            long fromMemory = _queue.Count(entry => entry.FromMemoryQueue) + _inFlightFromMemory;
            _queue.Clear();
            (_inFlight, _inFlightFromMemory) = (0, 0);
            _generation++;
            _lost += all;
            _lostFromMemory += fromMemory;
            SignalDrainedLocked();
            return all - fromMemory;
        }
    }
}
