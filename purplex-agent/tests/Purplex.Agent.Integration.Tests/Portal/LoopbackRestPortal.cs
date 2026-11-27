using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>
/// 루프백 모의 포털의 REST 쪽(PORTAL-002·003 시험이 함께 쓴다). 127.0.0.1의 빈 포트에 열고 요청마다 정해진 본문으로 답한다.
/// 받은 방법, 경로, Authorization·Accept 헤더를 기록한다. 시험이 끝나면 닫는다.
/// </summary>
internal sealed class LoopbackRestPortal : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private Task _loop = Task.CompletedTask;

    /// <summary>답할 본문 바이트.</summary>
    public byte[] Body { get; init; } = [];

    public int StatusCode { get; init; } = 200;

    public string ContentType { get; init; } = "application/json";

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string? Method { get; private set; }

    public string? RequestPath { get; private set; }

    public string? Authorization { get; private set; }

    public string? Accept { get; private set; }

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
            try
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            var lines = await ReadHeaderLinesAsync(stream);
            if (lines.Length == 0)
            {
                return;
            }

            var requestLine = lines[0].Split(' ');
            Method = requestLine[0];
            RequestPath = requestLine[1];
            Authorization = HeaderValue(lines, "Authorization");
            Accept = HeaderValue(lines, "Accept");
            var head = $"HTTP/1.1 {StatusCode} Reply\r\nContent-Type: {ContentType}\r\nContent-Length: {Body.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), _stop.Token);
            await stream.WriteAsync(Body, _stop.Token);
        }
    }

    private static string? HeaderValue(string[] lines, string name) => lines
        .Skip(1)
        .Select(line => line.Split(':', 2))
        .Where(parts => parts.Length == 2 && string.Equals(parts[0], name, StringComparison.OrdinalIgnoreCase))
        .Select(parts => parts[1].Trim())
        .FirstOrDefault();

    private async Task<string[]> ReadHeaderLinesAsync(NetworkStream stream)
    {
        var buffer = new List<byte>();
        var one = new byte[1];
        while (!(buffer.Count >= 4 && buffer[^4] == 13 && buffer[^3] == 10 && buffer[^2] == 13 && buffer[^1] == 10))
        {
            if (await stream.ReadAsync(one, _stop.Token) == 0)
            {
                return [];
            }

            buffer.Add(one[0]);
        }

        return Encoding.ASCII.GetString([.. buffer]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }
}
