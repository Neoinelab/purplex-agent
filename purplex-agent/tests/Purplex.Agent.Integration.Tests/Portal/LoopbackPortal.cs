using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>
/// 루프백 모의 포털(PORTAL-001 BR-65·BR-67). 127.0.0.1의 빈 포트에만 열고 관리자 권한이 필요 없도록 소켓 위에서 직접 핸드셰이크를 처리한다.
/// 요청 경로와 Authorization 헤더, 받은 텍스트와 Close 코드를 기록한다. 시험이 끝나면 닫는다.
/// </summary>
internal sealed class LoopbackPortal : IAsyncDisposable
{
    private const string AcceptGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<string> _texts = new();
    private readonly TaskCompletionSource<int> _closeCode = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _firstText = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _connections;
    private Task _loop = Task.CompletedTask;

    public int? RejectStatus { get; init; }

    /// <summary>연결되면 먼저 실행한다(예: Close를 보내거나 큰 메시지를 보낸다). 끝난 뒤 받기 반복으로 넘어간다.</summary>
    public Func<WebSocket, CancellationToken, Task>? OnConnected { get; init; }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string? RequestPath { get; private set; }

    public string? Authorization { get; private set; }

    public int ConnectionCount => Volatile.Read(ref _connections);

    public Task<int> CloseCode => _closeCode.Task;

    public Task<string> FirstText => _firstText.Task;

    public IReadOnlyCollection<string> Texts => _texts;

    public void Start()
    {
        _listener.Start();
        _loop = Task.Run(AcceptLoopAsync);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _loop.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or ObjectDisposedException)
        {
            // 시험 정리 중 반복이 이미 끝났다.
        }

        _stop.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client));
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "WebSocket 핸드셰이크 규격(RFC 6455)이 정한 SHA-1이다.")]
    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            var headers = await ReadRequestAsync(stream);
            if (headers is null)
            {
                return;
            }

            if (RejectStatus is { } status)
            {
                var reply = $"HTTP/1.1 {status} Rejected\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), _stop.Token);
                return;
            }

            var key = headers["Sec-WebSocket-Key"];
            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + AcceptGuid)));
            var response = $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _stop.Token);
            Interlocked.Increment(ref _connections);
            using var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });
            if (OnConnected is not null)
            {
                await OnConnected(socket, _stop.Token);
            }

            await ReceiveLoopAsync(socket);
        }
    }

    private async Task<Dictionary<string, string>?> ReadRequestAsync(NetworkStream stream)
    {
        var buffer = new List<byte>();
        var one = new byte[1];
        while (!EndsWithBlankLine(buffer))
        {
            if (await stream.ReadAsync(one, _stop.Token) == 0)
            {
                return null;
            }

            buffer.Add(one[0]);
        }

        var lines = Encoding.ASCII.GetString([.. buffer]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        RequestPath = lines[0].Split(' ')[1];
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            headers[line[..colon]] = line[(colon + 1)..].Trim();
        }

        Authorization = headers.GetValueOrDefault("Authorization");
        return headers;
    }

    private static bool EndsWithBlankLine(List<byte> bytes) =>
        bytes.Count >= 4 && bytes[^4] == 13 && bytes[^3] == 10 && bytes[^2] == 13 && bytes[^1] == 10;

    private async Task ReceiveLoopAsync(WebSocket socket)
    {
        var buffer = new byte[65536];
        var message = new List<byte>();
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(buffer, _stop.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    _closeCode.TrySetResult((int)(result.CloseStatus ?? WebSocketCloseStatus.Empty));
                    return;
                }

                message.AddRange(buffer.AsSpan(0, result.Count).ToArray());
                if (result.EndOfMessage)
                {
                    var text = Encoding.UTF8.GetString([.. message]);
                    message.Clear();
                    _texts.Enqueue(text);
                    _firstText.TrySetResult(text);
                }
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or IOException)
        {
            _closeCode.TrySetResult(-1);
        }
    }
}
