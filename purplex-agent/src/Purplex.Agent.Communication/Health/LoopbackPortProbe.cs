using System.Net;
using System.Net.Sockets;
using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Communication.Health;

/// <summary>
/// 127.0.0.1의 TCP 포트에 연결을 한 번 시도한다(HEALTH-001 BR-9). 연결만 하고 바로 닫으며 SMB 메시지는 보내지 않는다.
/// 거부·제한 시간 초과·소켓 오류는 false이고, 소켓을 만들 수 없는 것처럼 소켓 오류가 아닌 예외는 그대로 던진다.
/// </summary>
public sealed class LoopbackPortProbe : ILoopbackPortProbe
{
    public async Task<bool> CanConnectAsync(int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), limit.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
