using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Wal;

/// <summary>
/// 채널 하나의 WAL(PIPE-001 3.2~3.5절). 이 파일은 쓰기 대기열과 배경 쓰기, EventWal.Reading.cs는 다시 보내기와 진행 위치를 맡는다.
/// 파일 입출력은 잠금 밖에서 한다. 쓰는 중인 묶음 때문에 보내기 작업이 멈추지 않게 하려는 것이다(BR-9·BR-24).
/// </summary>
public sealed partial class EventWal : IAsyncDisposable, IQueueFailureSource
{
    private readonly object _gate = new();
    private readonly WalOptions _options;
    private readonly WalPorts _ports;
    private readonly WalBatchWriter _writer;
    private readonly LossNotice _queueFullNotice;
    private readonly LinkedList<WalQueued> _queue = new();
    private int _inFlight;
    private int _inFlightFromMemory;
    private long _generation;
    private long _pending;
    private long _lost;
    private long _writeErrors;
    private bool _disposed;
    private TaskCompletionSource? _arrival;
    private TaskCompletionSource? _batchFull;
    private TaskCompletionSource? _drained;

    public EventWal(WalOptions options, WalPorts ports)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(ports);
        _options = options;
        _ports = ports;
        _writer = new WalBatchWriter(options, ports);
        _queueFullNotice = new LossNotice(ports.Clock, (count, _) => ports.Log.Warning(WalLogText.QueueFull(options.Channel, count)));
    }

    public EventOrigin Channel => _options.Channel;

    /// <summary>쓰기 대기열과 쓰는 중인 묶음의 이벤트 수.</summary>
    public int QueuedCount
    {
        get
        {
            lock (_gate)
            {
                return _queue.Count + _inFlight + (_direct is null ? 0 : 1);
            }
        }
    }

    /// <summary>파일에 쓰였고 진행 위치 뒤에 있는 이벤트 수(BR-35).</summary>
    public long PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    /// <summary>이 WAL에서 잃은 이벤트 수(BR-40의 WAL 쪽 전부).</summary>
    public long LostCount
    {
        get
        {
            lock (_gate)
            {
                return _lost;
            }
        }
    }

    /// <summary>쓰기 오류가 난 시도 수(BR-13). Phase 7 지표가 쓴다.</summary>
    public long WriteErrorCount
    {
        get
        {
            lock (_gate)
            {
                return _writeErrors;
            }
        }
    }

    /// <summary>쓰기 대기열에 넣는다. 가득 차면 잃고 false다(BR-9). 기다리지 않는다.</summary>
    public bool TryEnqueue(NormalizedEvent item)
    {
        if (TryKeep(item))
        {
            return true;
        }

        lock (_gate)
        {
            _lost++;
            _queueFullNotice.Add(1);
        }

        return false;
    }

    /// <summary>쓰기 대기열에 자리가 있을 때만 넣는다. 자리가 없으면 부른 쪽이 이벤트를 계속 가지므로 잃음으로 세지 않는다.</summary>
    public bool TryKeep(NormalizedEvent item)
    {
        lock (_gate)
        {
            if (_queue.Count >= _options.ProducerCapacity)
            {
                return false;
            }

            AddLocked(item, fromMemoryQueue: false);
            return true;
        }
    }

    public async Task RunWriterAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await WaitForBatchAsync(cancellationToken).ConfigureAwait(false);
                var (taken, generation) = TakeBatch();
                var batch = taken.ConvertAll(entry => entry.Item);
                if (batch.Count == 0)
                {
                    continue;
                }

                WalBatchResult result;
                try
                {
                    result = await _writer.WriteAsync(batch, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    ReturnBatch(taken, generation);
                    throw;
                }

                if (result.Held)
                {
                    HoldBatch(taken, generation, result);
                    await Task.Delay(DiskRecheck, _ports.Clock, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                ApplyBatch(result, generation);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 멈춤 요청이다. 쓰지 못한 이벤트는 대기열에 남아 멈출 때 옮기기가 센다.
        }
    }

    private void AddLocked(NormalizedEvent item, bool fromMemoryQueue)
    {
        _queue.AddLast(new WalQueued(item, _ports.Clock.GetUtcNow(), fromMemoryQueue));
        SignalArrivalLocked();
        if (_queue.Count >= _options.CommitBatchSize)
        {
            _batchFull?.TrySetResult();
            _batchFull = null;
        }
    }

    private void SignalArrivalLocked()
    {
        _arrival?.TrySetResult();
        _arrival = null;
        if (DirectReadyLocked)
        {
            SignalReadableLocked();
        }
    }

    // 첫 이벤트가 든 뒤 CommitIntervalMs가 지났거나 CommitBatchSize만큼 모이면 묶음을 쓴다(BR-12).
    private async Task WaitForBatchAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task wait;
            var delay = TimeSpan.Zero;
            lock (_gate)
            {
                if (_queue.Count >= _options.CommitBatchSize)
                {
                    return;
                }

                if (_queue.First is { } first)
                {
                    // 시스템 시각이 뒤로 가도 묶음 시간보다 오래 기다리지 않는다.
                    var interval = TimeSpan.FromMilliseconds(_options.CommitIntervalMs);
                    delay = first.Value.At + interval - _ports.Clock.GetUtcNow();
                    delay = delay < interval ? delay : interval;
                    if (delay <= TimeSpan.Zero)
                    {
                        return;
                    }

                    _batchFull = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    wait = _batchFull.Task;
                }
                else
                {
                    _arrival = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    wait = _arrival.Task;
                }
            }

            if (delay <= TimeSpan.Zero)
            {
                await wait.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await Task.WhenAny(Task.Delay(delay, _ports.Clock, stop.Token), wait).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }
    }

    private (List<WalQueued> Batch, long Generation) TakeBatch()
    {
        lock (_gate)
        {
            var batch = new List<WalQueued>(Math.Min(_queue.Count, _options.CommitBatchSize));
            while (batch.Count < _options.CommitBatchSize && _queue.First is { } first)
            {
                batch.Add(first.Value);
                _queue.RemoveFirst();
            }

            _inFlight = batch.Count;
            _inFlightFromMemory = batch.Count(entry => entry.FromMemoryQueue);
            return (batch, _generation);
        }
    }

    private void ReturnBatch(List<WalQueued> batch, long generation)
    {
        lock (_gate)
        {
            if (generation != _generation)
            {
                return;
            }

            var now = _ports.Clock.GetUtcNow();
            for (var index = batch.Count - 1; index >= 0; index--)
            {
                _queue.AddFirst(batch[index] with { At = now });
            }

            (_inFlight, _inFlightFromMemory) = (0, 0);
            SignalArrivalLocked();
        }
    }

    private void ApplyBatch(WalBatchResult result, long generation)
    {
        lock (_gate)
        {
            if (generation == _generation)
            {
                // 어느 이벤트를 잃었는지는 모르므로 메모리 큐에서 온 것부터 잃었다고 본다. L510의 잃은 수가 작게 나오지 않게 하려는 것이다.
                _lostFromMemory += Math.Min(result.Lost, _inFlightFromMemory);
                (_inFlight, _inFlightFromMemory) = (0, 0);
                _lost += result.Lost;
                _writeErrors += result.Errors;
                _diskHeld &= result.Written == 0;
                NoteFailedBatchLocked(result);
                TrackWrittenLocked(result);
            }

            if (NothingToWriteLocked)
            {
                SignalDrainedLocked();
            }
        }
    }

    private void SignalDrainedLocked()
    {
        _drained?.TrySetResult();
        _drained = null;
    }
}
