using System.Net.WebSockets;
using System.Text;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Communication.Portal;

/// <summary>열린 WebSocket 하나. 받기와 보내기는 각각 한 번에 하나만 부른다(BR-38). Close는 프레임만 보내고 포털의 응답은 기다리지 않는다(BR-56).</summary>
internal sealed class WebSocketPortalConnection : IPortalConnection
{
    private const int NoStatusReceived = 1005;
    private const int ReceiveChunkBytes = 16 * 1024;

    private readonly ClientWebSocket _socket;
    private readonly byte[] _chunk = new byte[ReceiveChunkBytes];

    public WebSocketPortalConnection(ClientWebSocket socket)
    {
        _socket = socket;
    }

    public Task SendTextAsync(string text, CancellationToken cancellationToken) =>
        _socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, cancellationToken);

    public async Task<PortalFragment> ReceiveAsync(CancellationToken cancellationToken)
    {
        var result = await _socket.ReceiveAsync(_chunk, cancellationToken).ConfigureAwait(false);
        if (result.MessageType == WebSocketMessageType.Close)
        {
            return new PortalFragment(PortalFragmentKind.Close, [], true, (int?)result.CloseStatus ?? NoStatusReceived);
        }

        var kind = result.MessageType == WebSocketMessageType.Text ? PortalFragmentKind.Text : PortalFragmentKind.Binary;
        return new PortalFragment(kind, _chunk.AsSpan(0, result.Count).ToArray(), result.EndOfMessage, 0);
    }

    public Task CloseAsync(int code, string description, CancellationToken cancellationToken) =>
        _socket.CloseOutputAsync((WebSocketCloseStatus)code, description, cancellationToken);

    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        return ValueTask.CompletedTask;
    }
}
