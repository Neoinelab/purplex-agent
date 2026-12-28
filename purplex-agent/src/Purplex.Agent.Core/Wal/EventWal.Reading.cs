using System.Diagnostics.CodeAnalysis;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>다시 보내기(BR-25~BR-28), 진행 위치(BR-29~BR-31), 시작 확인(BR-32·BR-33). 읽기는 보내기 작업 하나만 한다.</summary>
public sealed partial class EventWal
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(1000);

    // 파일을 읽는 동안 수를 읽는 쪽(포털·쓰기 작업)을 막지 않으려고 읽기 잠금을 따로 둔다. 순서는 늘 _readGate → _gate다.
    private readonly object _readGate = new();
    private readonly List<WalSegment> _segments = [];
    private WalItem? _current;
    private WalSegment? _currentSegment;
    private ITimer? _saveTimer;
    private bool _hasFiles;
    private bool _positionFileMayExist;
    private TaskCompletionSource? _readable;

    public WalPosition Position
    {
        get
        {
            lock (_gate)
            {
                var first = _segments.Find(segment => segment.HasUnread || segment.Active) ?? _segments.LastOrDefault();
                return first?.Position ?? default;
            }
        }
    }

    /// <summary>보낼 수 있는 다음 이벤트(BR-26). 쉬는 중이거나 없으면 false. Complete 전까지 같은 이벤트를 준다.</summary>
    public bool TryPeek([NotNullWhen(true)] out WalItem? item)
    {
        lock (_readGate)
        {
            List<WalSegment> candidates;
            lock (_gate)
            {
                item = _resting || _disposed ? null : _current;
                if (item is not null || _resting || _disposed)
                {
                    return item is not null;
                }

                candidates = [.. _segments];
            }

            foreach (var segment in candidates)
            {
                if (ReadFrom(segment) is { } found)
                {
                    lock (_gate)
                    {
                        (_current, _currentSegment) = (found, segment);
                    }

                    item = found;
                    return true;
                }

                if (IsResting)
                {
                    return false;
                }
            }

            FinishIfEmpty();
            item = TakeDirect();
            return item is not null;
        }
    }

    /// <summary>보낸 결과(BR-27). 보냄·보낼 수 없음은 진행 위치를 옮기고, 다시 보낼 수 있음은 ConsumerRetryMs 동안 쉰다.</summary>
    public void Complete(WalItem item, SendResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_readGate)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(item, _current))
                {
                    return;
                }

                if (_currentSegment is not { } segment)
                {
                    CompleteDirectLocked(result);
                    return;
                }

                if (result.Kind == SendResultKind.Retryable)
                {
                    StartRestLocked();
                    return;
                }

                _lost += result.Kind == SendResultKind.Unsendable ? 1 : 0;
                segment.ReadOffset = Math.Max(segment.ReadOffset, item.End.Offset);
                segment.EventsLeft = Math.Max(0, segment.EventsLeft - 1);
                _pending = Math.Max(0, _pending - 1);
                (_current, _currentSegment) = (null, null);
                _saveTimer ??= _ports.Clock.CreateTimer(_ => SaveFromTimer(), null, SaveDelay, Timeout.InfiniteTimeSpan);
                CleanUpLocked();
            }

            FinishIfEmpty();
        }
    }

    /// <summary>보낼 수 있는 이벤트가 생길 때까지 기다린다. 보내기 작업이 메모리 큐와 함께 기다리는 데 쓴다.</summary>
    public Task WaitReadableAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_disposed && !_resting && (_current is not null || DirectReadyLocked || _segments.Exists(segment => segment.HasUnread)))
            {
                return Task.CompletedTask;
            }

            _readable ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _readable.Task.WaitAsync(cancellationToken);
        }
    }

    private void TrackWrittenLocked(WalBatchResult result)
    {
        foreach (var own in _segments.Where(segment => !segment.Previous))
        {
            own.Active = own.Number == result.ActiveSegment;
        }

        if (result.Written == 0 || result.ActiveSegment is not { } number)
        {
            return;
        }

        var segment = _segments.Find(candidate => candidate.Number == number && !candidate.Previous);
        if (segment is null)
        {
            segment = new WalSegment(number, previous: false) { ReadOffset = WalSegmentHeader.Size, Active = true };
            _segments.Add(segment);
            _segments.Sort((left, right) => left.Number.CompareTo(right.Number));
        }

        segment.Limit = result.Length;
        segment.EventsLeft += result.Written;
        _pending += result.Written;
        _hasFiles = true;
        SignalReadableLocked();
    }

    private WalItem? ReadFrom(WalSegment segment)
    {
        long limit;
        bool final;
        lock (_gate)
        {
            if (!_segments.Contains(segment) || !segment.HasUnread)
            {
                return null;
            }

            (limit, final) = (segment.Limit, !segment.Active);
        }

        try
        {
            return ReadEvent(segment, limit, final);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            RestAfterReadFailure(segment, exception);
            return null;
        }
    }

    private WalItem? ReadEvent(WalSegment segment, long limit, bool final)
    {
        var reader = segment.Reader ??= new WalEventReader(new WalRecordCursor(_ports.Folder.OpenRead(segment.Name), segment.ReadOffset), _options.Channel);
        while (true)
        {
            var step = reader.Next(limit, final);
            if (step.Kind == WalReadKind.Event)
            {
                return new WalItem(step.Event!, new WalPosition(segment.Number, step.Offset));
            }

            if (step.Kind == WalReadKind.End)
            {
                MarkRead(segment, reader.SafeOffset);
                return null;
            }

            // 이전 실행의 세그먼트는 시작 확인에서 이미 로그를 남기고 잃은 수를 셌다.
            if (!segment.Previous)
            {
                CountReadLoss(segment, step, reader);
            }
        }
    }

    private void CountReadLoss(WalSegment segment, WalReadStep step, WalEventReader reader)
    {
        WalReadNotes.Write(_ports.Log, new WalReadNote(_options.Channel, segment.Name, step));
        if (step.Kind != WalReadKind.Lost)
        {
            return;
        }

        lock (_gate)
        {
            var counted = Math.Min(step.Count, segment.EventsLeft);
            segment.EventsLeft -= counted;
            _pending -= counted;
            _lost += step.Count;

            // 센 구간 뒤로 읽을 위치를 옮겨야 읽기 실패(BR-80) 뒤 다시 열 때 같은 레코드를 또 세지 않는다.
            // 뒤에 꺼낼 결과가 남아 있으면 SafeOffset이 아직 보내지 않은 이벤트 뒤일 수 있어 옮기지 않는다(BR-28).
            if (!reader.HasReady)
            {
                segment.ReadOffset = Math.Max(segment.ReadOffset, reader.SafeOffset);
            }
        }
    }

    private void MarkRead(WalSegment segment, long offset)
    {
        lock (_gate)
        {
            segment.ReadOffset = Math.Max(segment.ReadOffset, offset);
            if (segment.Consumed && segment.EventsLeft > 0)
            {
                // 다 읽었는데 남은 수가 있으면 그만큼은 읽을 수 없었던 것이다.
                _pending -= segment.EventsLeft;
                _lost += segment.EventsLeft;
                segment.EventsLeft = 0;
            }

            CleanUpLocked();
        }
    }

    private void SignalReadableLocked()
    {
        _readable?.TrySetResult();
        _readable = null;
    }
}
