using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 메모리 큐에서 꺼내 전송 창구로 넘긴다(BR-88). 실패해도 다음 이벤트로 넘어가고, 종료 요청을 받으면 지금 보내는 이벤트까지만 처리한다.
/// </summary>
public sealed class EventConsumer
{
    private readonly EventMemoryQueue _queue;
    private readonly IEventTransport _transport;
    private readonly IAgentLog _log;
    private long _failedCount;

    public EventConsumer(EventMemoryQueue queue, IEventTransport transport, IAgentLog log)
    {
        _queue = queue;
        _transport = transport;
        _log = log;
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
            if (!await _transport.SendAsync(next, cancellationToken).ConfigureAwait(false))
            {
                CountFailure("전송 창구가 이벤트를 받지 못했습니다");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 종료 요청 중에 끊긴 전송은 실패로 세지 않는다.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            CountFailure($"이벤트 전송 중 예외가 났습니다: {exception.GetType().Name}");
        }
    }

    private void CountFailure(string message)
    {
        Interlocked.Increment(ref _failedCount);
        _log.Warning(message);
    }
}
