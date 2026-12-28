using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 채널 하나의 WAL에 쌓인 이벤트를 전송 창구로 넘긴다(PIPE-001 BR-25~BR-27). 새 이벤트를 보내는 <see cref="FreshEventSender"/>와 동시에 돈다.
/// 그 WAL 읽기는 이 작업 하나만 한다. 종료 요청을 받으면 지금 보내는 이벤트까지만 처리한다.
/// </summary>
internal sealed class WalResender
{
    private readonly EventWal _wal;
    private readonly IEventTransport _transport;

    public WalResender(EventWal wal, IEventTransport transport)
    {
        _wal = wal;
        _transport = transport;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var waits = new WorkWaits([_wal.WaitReadableAsync], cancellationToken);
        while (!cancellationToken.IsCancellationRequested)
        {
            if (_wal.TryPeek(out var item))
            {
                await SendAsync(item, cancellationToken).ConfigureAwait(false);
            }
            else if (!await waits.WaitAnyAsync().ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private async Task SendAsync(WalItem item, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _transport.SendStoredAsync(item.Event, cancellationToken).ConfigureAwait(false);
            _wal.Complete(item, result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 파일의 이벤트는 진행 위치를 옮기지 않아 다음 실행이 다시 보내고, 대기열에서 바로 꺼낸 것은 되돌려 멈출 때 쓰거나 센다.
            _wal.Release(item);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _wal.Fail(item, exception);
        }
    }
}
