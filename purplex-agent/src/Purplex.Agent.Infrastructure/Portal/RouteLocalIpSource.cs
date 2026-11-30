using System.Net;
using System.Net.Sockets;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>포털 호스트로 가는 경로가 쓰는 로컬 IPv4(BR-29). UDP 소켓을 맞추기만 하고 패킷은 보내지 않는다.</summary>
public sealed class RouteLocalIpSource : IAgentIpSource
{
    private const string Unknown = "0.0.0.0";
    private const int ProbePort = 65530;

    public string Local(string portalHost)
    {
        try
        {
            var target = Dns.GetHostAddresses(portalHost).FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork);
            if (target is null)
            {
                return Unknown;
            }

            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(target, ProbePort);
            return ((IPEndPoint)socket.LocalEndPoint!).Address.ToString();
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException or InvalidOperationException)
        {
            // 구하지 못해도 연결은 계속한다. 값을 모르면 0.0.0.0이다.
            return Unknown;
        }
    }
}
