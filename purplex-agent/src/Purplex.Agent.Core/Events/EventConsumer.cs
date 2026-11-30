namespace Purplex.Agent.Core.Events;

/// <summary>
/// 메모리 큐에서 꺼내 전송 창구로 넘긴다(LDAP-001 BR-88). 실패해도 다음 이벤트로 넘어가고, 종료 요청을 받으면 지금 보내는 이벤트까지만 처리한다.
/// PIPE-001 전까지 보내지 못한 이벤트는 실패로 세고 버린다(COLL-001 BR-67).
/// </summary>
public sealed class EventConsumer
{
    private static readonly TimeSpan WarningInterval = TimeSpan.FromSeconds(60);

    private readonly EventMemoryQueue _queue;
    private readonly IEventTransport _transport;
    private readonly EventConsumerReporting _reporting;
    private long _failedCount;
    private DateTimeOffset? _lastWarning;

    public EventConsumer(EventMemoryQueue queue, IEventTransport transport, EventConsumerReporting reporting)
    {
        _queue = queue;
        _transport = transport;
        _reporting = reporting;
    }

    public long FailedCount => Interlocked.Read(ref _failedCount);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (_queue.TryDequeue(out var next) && next is not null)
            {
                await SendOneAsync(next, cancellationToken).ConfigureAwait(false);
            }
            else if (!await WaitForItemAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private async Task<bool> WaitForItemAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _queue.WaitForItemAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task SendOneAsync(NormalizedEvent next, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _transport.SendAsync(next, cancellationToken).ConfigureAwait(false);
            if (result.Kind != SendResultKind.Sent)
            {
                // 원인 로그는 전송 창구가 상태가 바뀔 때만 남긴다. 여기서 이벤트마다 경고하면 Collector가 꺼진 동안 로그가 넘친다(BR-68).
                Interlocked.Increment(ref _failedCount);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 종료 요청 중에 끊긴 전송은 실패로 세지 않는다.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Interlocked.Increment(ref _failedCount);
            WarnUnexpected(exception);
        }
    }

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
