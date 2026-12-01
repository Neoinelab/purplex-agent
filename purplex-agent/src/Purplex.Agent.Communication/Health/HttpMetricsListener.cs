using System.Globalization;
using System.Net;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Health;

/// <summary>
/// 지표 HTTP 수신(HEALTH-001 BR-45~BR-50). 루프백 주소 두 곳(<c>localhost</c>, <c>127.0.0.1</c>)에서만 받고 요청은 하나씩 처리한다.
/// 요청이 올 때 새로 계산하지 않고 판정이 갱신해 둔 값만 읽는다. 어떤 요청 오류도 보호와 이벤트 처리에 번지지 않는다.
/// </summary>
public sealed class HttpMetricsListener : IMetricsListener
{
    private static readonly long ErrorLogIntervalMs = 60_000;
    private static readonly TimeSpan ErrorPause = TimeSpan.FromMilliseconds(200);

    private readonly HealthMetricsBoard _board;
    private readonly IAgentLog _log;
    private readonly CancellationTokenSource _stop = new();
    private HttpListener? _listener;
    private Task _loop = Task.CompletedTask;
    private long _lastErrorLogAt = long.MinValue;
    private int _disposed;

    public HttpMetricsListener(HealthMetricsBoard board, IAgentLog log)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(log);
        _board = board;
        _log = log;
    }

    /// <summary>주소를 열지 못하면 <see cref="HttpListenerException"/> 등을 그대로 던진다(호출하는 쪽이 H3으로 남긴다).</summary>
    public void Start(int port)
    {
        var portText = port.ToString(CultureInfo.InvariantCulture);
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{portText}/");
        listener.Prefixes.Add($"http://127.0.0.1:{portText}/");
        try
        {
            listener.Start();
        }
        catch
        {
            listener.Close();
            throw;
        }

        _listener = listener;
        _loop = Task.Run(() => ServeAsync(listener), CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        if (_listener is { } listener)
        {
            listener.Close();
            await _loop.ConfigureAwait(false);
        }

        _stop.Dispose();
    }

    private async Task ServeAsync(HttpListener listener)
    {
        while (!_stop.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                // 닫는 중이면 정상 종료다. 아니면 다음 요청을 받는다.
                if (_stop.IsCancellationRequested || !listener.IsListening)
                {
                    return;
                }

                WarnRequestFailed(exception);
                if (!await PauseAsync().ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            if (!LoopbackPeer.IsLoopback(context.Request.RemoteEndPoint))
            {
                // 루프백이 아닌 요청은 응답 없이 연결을 끊는다(BR-45).
                RejectQuietly(context);
                continue;
            }

            Answer(context);
        }
    }

    // 같은 예외가 계속 나도 쉬지 않고 돌지 않게 잠깐 쉰다. 멈추라는 요청이면 false.
    private async Task<bool> PauseAsync()
    {
        try
        {
            await Task.Delay(ErrorPause, _stop.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private static void RejectQuietly(HttpListenerContext context)
    {
        try
        {
            context.Response.Abort();
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
        {
            // 상대가 먼저 끊은 연결이다.
        }
    }

    private void Answer(HttpListenerContext context)
    {
        try
        {
            var reply = MetricsResponse.For(context.Request.HttpMethod, context.Request.RawUrl ?? "/", _board.Current);
            context.Response.StatusCode = reply.StatusCode;
            if (reply.ContentType is not null)
            {
                context.Response.ContentType = reply.ContentType;
            }

            context.Response.ContentLength64 = reply.Body.Length;
            context.Response.OutputStream.Write(reply.Body);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 요청 하나의 실패다. 다음 요청을 계속 받는다(BR-49).
            WarnRequestFailed(exception);
        }
        finally
        {
            CloseQuietly(context);
        }
    }

    private static void CloseQuietly(HttpListenerContext context)
    {
        try
        {
            context.Response.Close();
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
        {
            // 상대가 먼저 끊은 연결이다.
        }
    }

    // H4는 60초에 한 줄까지만 남긴다.
    private void WarnRequestFailed(Exception exception)
    {
        var now = Environment.TickCount64;
        if (_lastErrorLogAt != long.MinValue && now - _lastErrorLogAt < ErrorLogIntervalMs)
        {
            return;
        }

        _lastErrorLogAt = now;
        _log.Warning($"지표 요청을 처리하지 못했습니다 ({exception.GetType().Name})");
    }
}
