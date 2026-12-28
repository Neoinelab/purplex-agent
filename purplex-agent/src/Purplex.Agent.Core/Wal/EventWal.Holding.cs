using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>
/// 디스크 사용률 상한이나 쓰기 오류로 쓰지 못한 이벤트를 붙잡아 두고, 디스크를 거치지 않고 보내는 일(PIPE-001 BR-13·BR-42).
/// 디스크에 써야만 나갈 수 있으면 Collector가 살아나도 먼저 받은 이벤트가 갇히고, 다 보낸 파일도 지우지 못해 디스크가 계속 차 있게 된다.
/// </summary>
public sealed partial class EventWal
{
    private static readonly TimeSpan HoldRetry = TimeSpan.FromSeconds(1);

    private bool _held;
    private WalQueued? _direct;

    /// <summary>보내지 못하고 멈추게 된 이벤트를 돌려놓는다. 파일에서 읽은 것은 진행 위치를 옮기지 않았으므로 할 일이 없다.</summary>
    public void Release(WalItem item)
    {
        lock (_gate)
        {
            if (ReferenceEquals(item, _current))
            {
                ReturnDirectLocked();
            }
        }
    }

    // 쓰는 중인 묶음이 있으면 그 이벤트가 먼저 받은 것이다. 묶음이 돌아온 뒤에 맨 앞부터 보낸다.
    private bool DirectReadyLocked => _held && _queue.Count > 0 && _inFlight == 0;

    private bool NothingToWriteLocked => _queue.Count == 0 && _inFlight == 0 && _direct is null;

    // 여기서 묶음을 버리면 먼저 받은 이벤트부터 잃는다. 대기열 앞에 되돌려 두면 대기열이 찬 뒤 새 이벤트가 버려진다.
    private void HoldBatch(List<WalQueued> batch, long generation, WalBatchResult result)
    {
        lock (_gate)
        {
            if (generation == _generation)
            {
                _held = true;
                _writeErrors += result.Errors;
                NoteFailedBatchLocked(result);
                TrackWrittenLocked(result);
            }
        }

        ReturnBatch(batch, generation);
    }

    private WalItem? TakeDirect()
    {
        lock (_gate)
        {
            if (_resting || _disposed || !DirectReadyLocked)
            {
                return null;
            }

            _direct = _queue.First!.Value;
            _queue.RemoveFirst();
            _current = new WalItem(_direct.Value.Item, default);
            return _current;
        }
    }

    // 대기열에서 이미 뺐으므로 보냈으면 더 할 일이 없다. 보내지 못했으면 되돌려 디스크에 쓸 기회도 다시 준다.
    private void CompleteDirectLocked(SendResult result)
    {
        if (result.Kind == SendResultKind.Retryable)
        {
            ReturnDirectLocked();
            StartRestLocked();
            return;
        }

        _lost += result.Kind == SendResultKind.Unsendable ? 1 : 0;
        (_direct, _current) = (null, null);
        if (NothingToWriteLocked)
        {
            SignalDrainedLocked();
        }
    }

    private void ReturnDirectLocked()
    {
        if (_direct is { } entry)
        {
            _queue.AddFirst(entry);
            (_direct, _current) = (null, null);
            SignalArrivalLocked();
        }
    }
}
