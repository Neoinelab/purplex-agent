using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 열린 포털 연결 하나와 그 연결의 끊김 원인. 보내기는 한 번에 하나씩이고(BR-38), 끊김 원인은 처음 정한 것이 이긴다.
/// 끊기면 받기를 깨워 연결 관리 루프가 다음 단계로 가게 한다.
/// </summary>
public sealed class PortalSession : IAsyncDisposable
{
    private static readonly TimeSpan SendLimit = TimeSpan.FromSeconds(10);

    private readonly IPortalConnection _connection;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly CancellationTokenSource _lost = new();
    private string? _cause;

    public PortalSession(IPortalConnection connection, PortalIdentity identity, TimeProvider clock)
    {
        _connection = connection;
        Identity = identity;
        _clock = clock;
    }

    public PortalIdentity Identity { get; }

    public bool IsAlive => Volatile.Read(ref _cause) is null;

    public string? LostCause => Volatile.Read(ref _cause);

    /// <summary>연결이 끊기면 취소되는 토큰. 긴 일(조각 보내기, 실시간 전송)이 끊김을 바로 알아채는 데 쓴다.</summary>
    public CancellationToken LostToken => _lost.Token;

    public void Fail(string cause)
    {
        if (Interlocked.CompareExchange(ref _cause, cause, null) is null)
        {
            _lost.Cancel();
        }
    }

    /// <summary>끊김 원인을 정하지 않고 보낸다. 종료 때 제한 시간을 바꿔 쓴다.</summary>
    public async Task<PortalSendOutcome> SendAsync(string text, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(limit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            await _sendGate.WaitAsync(linked.Token).ConfigureAwait(false);
            try
            {
                await _connection.SendTextAsync(text, linked.Token).ConfigureAwait(false);
            }
            finally
            {
                _sendGate.Release();
            }

            return new PortalSendOutcome(PortalSendStatus.Sent);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new PortalSendOutcome(PortalSendStatus.Cancelled);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            return new PortalSendOutcome(PortalSendStatus.TimedOut);
        }
        catch (Exception exception)
        {
            // 보내기 실패는 연결이 끊긴 것으로 다루므로 부르는 쪽이 결과로 받아 처리한다.
            return new PortalSendOutcome(PortalSendStatus.Failed, exception);
        }
    }

    /// <summary>10초 제한으로 보내고, 실패하면 연결이 끊긴 것으로 기록한다(BR-19). 보냈으면 참이다.</summary>
    public Task<bool> SendOrFailAsync(string text, CancellationToken cancellationToken) => SendOrFailAsync(text, SendLimit, cancellationToken);

    /// <summary>제한 시간을 정해 보낸다. 느린 회선에서 큰 조각을 보내는 일처럼 10초로는 모자란 보내기가 쓴다.</summary>
    public async Task<bool> SendOrFailAsync(string text, TimeSpan limit, CancellationToken cancellationToken)
    {
        var outcome = await SendAsync(text, limit, cancellationToken).ConfigureAwait(false);
        switch (outcome.Status)
        {
            case PortalSendStatus.Sent:
                return true;
            case PortalSendStatus.TimedOut:
                Fail(PortalFailureText.SendTimeout);
                return false;
            case PortalSendStatus.Failed:
                Fail(PortalFailureText.SendError(outcome.Failure!));
                return false;
            default:
                return false;
        }
    }

    /// <summary>끊겨서 깨어났으면 null이다. 멈추라는 취소는 그대로 던진다.</summary>
    public async Task<PortalFragment?> ReceiveAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lost.Token);
        try
        {
            return await _connection.ReceiveAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !IsAlive)
        {
            return null;
        }
    }

    /// <summary>Close 프레임을 보낸다. 제한 시간 안에 끝나지 않거나 실패하면 조용히 그만둔다(BR-56).</summary>
    public async Task<bool> TryCloseAsync(int code, string description, TimeSpan limit)
    {
        using var timeout = new CancellationTokenSource(limit, _clock);
        try
        {
            await _connection.CloseAsync(code, description, timeout.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or System.Net.WebSockets.WebSocketException or ObjectDisposedException)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync().ConfigureAwait(false);
        _lost.Dispose();
        _sendGate.Dispose();
    }
}
