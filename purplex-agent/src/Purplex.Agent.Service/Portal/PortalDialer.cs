using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>핸드셰이크 한 번의 결과. 연결이 있거나 실패 원인이 있다.</summary>
public sealed record PortalDialResult(IPortalConnection? Connection, string? Failure);

/// <summary>핸드셰이크를 30초 안에 끝내려 시도하고 실패를 원인 글자로 바꾼다(BR-17·BR-24).</summary>
public sealed class PortalDialer
{
    private static readonly TimeSpan HandshakeLimit = TimeSpan.FromSeconds(30);

    private readonly IPortalConnector _connector;
    private readonly PortalHandshakeRequests _requests;
    private readonly TimeProvider _clock;

    public PortalDialer(IPortalConnector connector, PortalHandshakeRequests requests, TimeProvider clock)
    {
        _connector = connector;
        _requests = requests;
        _clock = clock;
    }

    /// <summary>서비스가 멈추면 <see cref="OperationCanceledException"/>을 던진다.</summary>
    public async Task<PortalDialResult> DialAsync(CancellationToken stop)
    {
        var build = _requests.Build();
        if (build.Request is null)
        {
            return new PortalDialResult(null, build.Failure);
        }

        using var timeout = new CancellationTokenSource(HandshakeLimit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timeout.Token);
        try
        {
            var connection = await _connector.ConnectAsync(build.Request, linked.Token).ConfigureAwait(false);
            return new PortalDialResult(connection, null);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            return new PortalDialResult(null, PortalFailureText.HandshakeTimeout);
        }
        catch (PortalHandshakeRejectedException rejected)
        {
            return new PortalDialResult(null, PortalFailureText.Handshake(rejected));
        }
        catch (Exception exception) when (!stop.IsCancellationRequested)
        {
            // 멈춤이 아닌 취소를 포함해 어떤 오류든 이 시도의 실패 원인이 되고 다음 시도로 넘어간다(BR-22).
            return new PortalDialResult(null, PortalFailureText.Describe(exception));
        }
    }
}
