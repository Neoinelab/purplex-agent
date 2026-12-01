using System.Net;

namespace Purplex.Agent.Communication.Health;

/// <summary>요청을 보낸 쪽이 같은 PC(루프백)인지 가르는 순수 판정(HEALTH-001 BR-45). 소켓 없이 주소만으로 확인한다.</summary>
public static class LoopbackPeer
{
    /// <summary>주소가 없거나 루프백이 아니면 false. IPv4에 실린 IPv6 주소(::ffff:127.0.0.1)도 루프백으로 본다.</summary>
    public static bool IsLoopback(IPEndPoint? remote)
    {
        if (remote is null)
        {
            return false;
        }

        var address = remote.Address;
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return IPAddress.IsLoopback(address);
    }
}
