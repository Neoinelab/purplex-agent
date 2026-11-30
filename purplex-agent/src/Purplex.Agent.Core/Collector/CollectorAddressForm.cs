using System.Net;
using System.Net.Sockets;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 주소 글자를 IPv4 형식에 맞춘다(COLL-001 BR-26). 링크 로컬 IPv6를 이 서버의 IPv4로 바꾸지 않는다.
/// 상대 주소를 이 서버의 주소로 바꾸면 요청자를 잘못 기록하기 때문이다(Q9).
/// </summary>
public static class CollectorAddressForm
{
    private const string IPv4Loopback = "127.0.0.1";

    public static string Unify(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return string.Empty;
        }

        var scope = text.IndexOf('%', StringComparison.Ordinal);
        var bare = scope < 0 ? text : text[..scope];
        if (!IPAddress.TryParse(bare, out var address) || !LooksLikeAddress(bare, address))
        {
            return text;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return address.ToString();
        }

        if (address.Equals(IPAddress.IPv6Loopback))
        {
            return IPv4Loopback;
        }

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }

    // IPAddress.TryParse는 "12"나 "1.2" 같은 줄인 IPv4 표기도 받는다. 그런 글자는 주소로 보지 않고 그대로 보낸다.
    private static bool LooksLikeAddress(string text, IPAddress address) =>
        address.AddressFamily != AddressFamily.InterNetwork || text.Count(character => character == '.') == 3;
}
