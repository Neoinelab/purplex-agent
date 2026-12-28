using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>채널 하나의 새 이벤트를 꺼낼 큐와, 보내지 못했을 때 보관할 WAL. WAL이 없으면 보관하지 못한다.</summary>
internal sealed record FreshEventSource(EventMemoryQueue Queue, EventOrigin Channel, EventWal? Wal);

/// <summary>
/// 채널 하나의 새 이벤트를 메모리 큐에서 꺼내 전송 창구로 넘긴다(LDAP-001 BR-88, PIPE-001 BR-7·BR-8).
/// 종료 요청을 받으면 지금 보내는 이벤트까지만 처리한다.
/// </summary>
internal sealed class FreshEventSender
{
    private static readonly TimeSpan Rest = TimeSpan.FromSeconds(1);

    private readonly FreshEventSource _source;
    private readonly IEventTransport _transport;
    private readonly UnexpectedSendWarning _warning;
    private readonly TimeProvider _clock;
    private long _failedCount;
    private long? _restStart;

    public FreshEventSender(FreshEventSource source, IEventTransport transport, UnexpectedSendWarning warning)
    {
        _source = source;
        _transport = transport;
        _warning = warning;
        _clock = warning.Clock;
    }

    public long FailedCount => Interlocked.Read(ref _failedCount);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var waits = new WorkWaits([WaitForWorkAsync], cancellationToken);
        while (!cancellationToken.IsCancellationRequested)
        {
            if (RestLeft() <= TimeSpan.Zero && _source.Queue.TryDequeue(_source.Channel, out var next))
            {
                await SendAsync(next, cancellationToken).ConfigureAwait(false);
            }
            else if (!await waits.WaitAnyAsync().ConfigureAwait(false))
            {
                return;
            }
        }
    }

    // 시스템 시각이 뒤로 가도 쉬는 시간이 늘지 않도록 시각이 아니라 흐른 시간으로 잰다.
    private TimeSpan RestLeft() => _restStart is { } start ? Rest - _clock.GetElapsedTime(start) : TimeSpan.Zero;

    // 쉬는 동안에는 큐에 이벤트가 있어도 깨어나지 않는다. 그러지 않으면 보낼 수 없는 이벤트를 쉼 없이 되풀이해 보낸다.
    private Task WaitForWorkAsync(CancellationToken cancellationToken) =>
        RestLeft() is var left && left > TimeSpan.Zero
            ? Task.Delay(left, _clock, cancellationToken)
            : _source.Queue.WaitForItemAsync(_source.Channel, cancellationToken);

    private async Task SendAsync(NormalizedEvent next, CancellationToken cancellationToken)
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
            _source.Wal?.EnqueueForShutdown(next);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Keep(next);
            _warning.Write(exception);
        }
    }

    private void Keep(NormalizedEvent item)
    {
        if (_source.Wal is not { } wal)
        {
            Interlocked.Increment(ref _failedCount);
            return;
        }

        if (!wal.TryKeep(item))
        {
            // 보관할 자리가 없다. 여기서 버리면 먼저 받은 이벤트부터 잃으므로 되돌리고, 큐가 차서 새 이벤트가 버려지게 한다.
            _source.Queue.ReturnToFront(item);
            _restStart = _clock.GetTimestamp();
        }
    }
}
