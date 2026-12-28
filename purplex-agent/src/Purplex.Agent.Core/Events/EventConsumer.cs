using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 메모리 큐와 WAL에서 꺼내 전송 창구로 넘긴다(LDAP-001 BR-88, PIPE-001 BR-7·BR-8·BR-25). 메모리 큐 하나, WAL 하나를 번갈아 보낸다.
/// 새 이벤트가 WAL을 기다리지 않고, WAL도 새 이벤트에 밀려 멈추지 않게 하려는 것이다. 종료 요청을 받으면 지금 보내는 이벤트까지만 처리한다.
/// </summary>
public sealed class EventConsumer
{
    private static readonly TimeSpan WarningInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan MemoryRest = TimeSpan.FromSeconds(1);

    private readonly EventMemoryQueue _queue;
    private readonly EventWal? _ldap;
    private readonly EventWal? _rpc;
    private readonly IEventTransport _transport;
    private readonly EventConsumerReporting _reporting;
    private long _failedCount;
    private DateTimeOffset? _lastWarning;
    private long? _memoryRestStart;
    private bool _rpcTurn;

    /// <summary>WAL 없이 보내기만 한다. 보내지 못한 이벤트는 보관할 곳이 없어 실패로 센다.</summary>
    public EventConsumer(EventMemoryQueue queue, IEventTransport transport, EventConsumerReporting reporting)
    {
        _queue = queue;
        _transport = transport;
        _reporting = reporting;
    }

    public EventConsumer(EventConsumerSources sources, IEventTransport transport, EventConsumerReporting reporting)
        : this(sources?.Queue ?? throw new ArgumentNullException(nameof(sources)), transport, reporting)
    {
        _ldap = sources.Ldap;
        _rpc = sources.Rpc;
    }

    /// <summary>메모리 큐 경로에서 "보낼 수 없음"으로 버린 수(BR-7). WAL 쪽 잃은 수는 각 WAL이 센다.</summary>
    public long FailedCount => Interlocked.Read(ref _failedCount);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var waits = CreateWaits(cancellationToken);
        while (!cancellationToken.IsCancellationRequested)
        {
            var busy = false;
            if (MemoryRestLeft() <= TimeSpan.Zero && _queue.TryDequeue(out var next) && next is not null)
            {
                await SendFromMemoryAsync(next, cancellationToken).ConfigureAwait(false);
                busy = true;
            }

            if (!cancellationToken.IsCancellationRequested && TakeWalTurn() is { } turn)
            {
                await SendFromWalAsync(turn.Wal, turn.Item, cancellationToken).ConfigureAwait(false);
                busy = true;
            }

            if (!busy && !await waits.WaitAnyAsync().ConfigureAwait(false))
            {
                return;
            }
        }
    }

    // LDAP·RPC WAL이 모두 보낼 수 있으면 차례를 번갈아 준다. 차례인 쪽이 보낼 것이 없으면 다른 쪽이 받는다.
    private (EventWal Wal, WalItem Item)? TakeWalTurn()
    {
        var (first, second) = _rpcTurn ? (_rpc, _ldap) : (_ldap, _rpc);
        foreach (var wal in new[] { first, second })
        {
            if (wal is not null && wal.TryPeek(out var item))
            {
                _rpcTurn = ReferenceEquals(wal, _ldap);
                return (wal, item);
            }
        }

        return null;
    }

    private WorkWaits CreateWaits(CancellationToken cancellationToken)
    {
        var sources = new List<Func<CancellationToken, Task>> { WaitForMemoryAsync };
        sources.AddRange(new[] { _ldap, _rpc }.OfType<EventWal>().Select(wal => (Func<CancellationToken, Task>)wal.WaitReadableAsync));
        return new WorkWaits(sources, cancellationToken);
    }

    // 시스템 시각이 뒤로 가도 쉬는 시간이 늘지 않도록 시각이 아니라 흐른 시간으로 잰다.
    private TimeSpan MemoryRestLeft() =>
        _memoryRestStart is { } start ? MemoryRest - _reporting.Clock.GetElapsedTime(start) : TimeSpan.Zero;

    // 쉬는 동안에는 큐에 이벤트가 있어도 깨어나지 않는다. 그러지 않으면 보낼 수 없는 이벤트를 쉼 없이 되풀이해 보낸다.
    private Task WaitForMemoryAsync(CancellationToken cancellationToken) =>
        MemoryRestLeft() is var left && left > TimeSpan.Zero
            ? Task.Delay(left, _reporting.Clock, cancellationToken)
            : _queue.WaitForItemAsync(cancellationToken);

    private async Task SendFromMemoryAsync(NormalizedEvent next, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _transport.SendAsync(next, cancellationToken).ConfigureAwait(false);
            if (result.Kind == SendResultKind.Retryable)
            {
                Keep(next);
            }
            else if (result.Kind == SendResultKind.Unsendable)
            {
                // 크기 초과는 다시 보내도 소용없어 WAL에 쓰지 않는다. 원인 로그는 전송 창구가 남긴다(COLL-001 BR-68).
                Interlocked.Increment(ref _failedCount);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 멈추는 중이라 취소된 이벤트도 버리지 않고 WAL에 둔다(BR-8).
            WalFor(next)?.EnqueueForShutdown(next);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Keep(next);
            WarnUnexpected(exception);
        }
    }

    private async Task SendFromWalAsync(EventWal wal, WalItem item, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _transport.SendAsync(item.Event, cancellationToken).ConfigureAwait(false);
            wal.Complete(item, result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 파일의 이벤트는 진행 위치를 옮기지 않아 다음 실행이 다시 보내고, 대기열에서 바로 꺼낸 것은 되돌려 멈출 때 쓰거나 센다.
            wal.Release(item);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            wal.Fail(item, exception);
        }
    }

    private void Keep(NormalizedEvent item)
    {
        if (WalFor(item) is { } wal)
        {
            if (!wal.TryKeep(item))
            {
                // 보관할 자리가 없다. 여기서 버리면 먼저 받은 이벤트부터 잃으므로 되돌리고, 큐가 차서 새 이벤트가 버려지게 한다.
                _queue.ReturnToFront(item);
                _memoryRestStart = _reporting.Clock.GetTimestamp();
            }

            return;
        }

        Interlocked.Increment(ref _failedCount);
    }

    private EventWal? WalFor(NormalizedEvent item) => item.Origin == EventOrigin.Rpc ? _rpc : _ldap;

    private void WarnUnexpected(Exception exception)
    {
        // consumer는 하나의 루프에서만 돌므로 마지막 경고 시각에 잠금이 필요 없다.
        var now = _reporting.Clock.GetUtcNow();
        if (_lastWarning is { } last && now - last < WarningInterval)
        {
            return;
        }

        _lastWarning = now;
        _reporting.Log.Warning($"이벤트 전송 중 예상하지 못한 예외가 났습니다: {exception.GetType().Name}");
    }
}
