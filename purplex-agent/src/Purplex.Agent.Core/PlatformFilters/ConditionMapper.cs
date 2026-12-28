using System.Globalization;
using System.Net;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>필터 하나의 Windows 조건 목록과, 조건마다 규칙 표기로 적은 글자(<c>uuid=..</c>, <c>ip=..</c>).</summary>
public sealed record MappedConditions(IReadOnlyList<WindowsCondition> Windows, IReadOnlyList<string> Parts)
{
    public string Text => string.Join(' ', Parts);
}

/// <summary>규칙의 match를 Windows 조건으로 옮긴다(BR-7, 4.3절). 순서는 uuid, opnum, ip, protocol, sid.</summary>
public static class ConditionMapper
{
    /// <summary>
    /// 필터 하나마다 한 묶음이다. opnum 목록은 opnum마다 나눈다. Windows 필터는 조건을 모두 맞아야 해서
    /// 한 필터에 opnum을 여러 개 넣으면 아무 호출도 막지 못할 수 있다(RPC-008 BR-13).
    /// </summary>
    public static IReadOnlyList<MappedConditions> MapEach(CanonicalMatch match)
    {
        // sid 글자는 수십 KB가 될 수 있어 한 번만 만들고 규칙의 모든 필터가 함께 쓴다.
        var sid = match.Sids is { } sids ? MapSids(sids) : null;
        return match.Opnums is { } opnums ? [.. opnums.Select(opnum => MapOne(match, opnum, sid))] : [MapOne(match, null, sid)];
    }

    /// <summary>필터 하나로 옮겨지는 match만 받는다. opnum이 여럿이면 조용히 버리지 않고 예외를 낸다.</summary>
    public static MappedConditions Map(CanonicalMatch match) => MapEach(match).Single();

    private static MappedConditions MapOne(CanonicalMatch match, string? opnum, MappedSid? sid)
    {
        var windows = new List<WindowsCondition>();
        var text = new List<string>();
        if (match.Uuid is { } uuid)
        {
            windows.Add(new(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, uuid));
            text.Add("uuid=" + uuid);
        }

        if (opnum is not null)
        {
            windows.Add(new(WindowsConditionField.Opnum, WindowsComparison.Equal, opnum));
            text.Add("opnum=" + opnum);
        }

        if (match.Ip is { } ip)
        {
            windows.Add(MapAddress(ip));
            text.Add("ip=" + ip);
        }

        if (match.Protocol is { } protocol)
        {
            windows.Add(MapProtocol(protocol));
            text.Add("protocol=" + protocol);
        }

        if (sid is not null)
        {
            windows.Add(sid.Condition);
            text.Add(sid.Text);
        }

        return new MappedConditions(windows, text);
    }

    // 조건을 SID마다 나누지 않는다. 하나의 조건이어야 필터 수와 가중치가 그대로다(RPC-007 BR-15).
    private static MappedSid MapSids(IReadOnlyList<string> sids) => new(
        new(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, SidDescriptor.Make([.. sids])),
        "sid=" + string.Join(',', sids));

    private static WindowsCondition MapAddress(string ip)
    {
        var slash = ip.IndexOf('/', StringComparison.Ordinal);
        var isV6 = ip.Contains(':', StringComparison.Ordinal);
        var field = isV6 ? WindowsConditionField.RemoteAddressV6 : WindowsConditionField.RemoteAddressV4;
        if (slash < 0)
        {
            return new(field, WindowsComparison.Equal, ip);
        }

        // IPv4는 Windows가 주소/마스크를 받고, IPv6는 주소/접두 길이를 받는다.
        var value = isV6 ? ip : ip[..slash] + "/" + MaskOf(int.Parse(ip[(slash + 1)..], CultureInfo.InvariantCulture));
        return new(field, WindowsComparison.InRange, value);
    }

    private static string MaskOf(int prefixLength)
    {
        var mask = prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);
        return new IPAddress([(byte)(mask >> 24), (byte)(mask >> 16), (byte)(mask >> 8), (byte)mask]).ToString();
    }

    private static WindowsCondition MapProtocol(string protocol) => protocol switch
    {
        "ncacn_ip_tcp" => new(WindowsConditionField.RpcProtocol, WindowsComparison.Equal, "Tcp"),
        "ncacn_np" => new(WindowsConditionField.RpcProtocol, WindowsComparison.Equal, "NamedPipe"),
        "ncacn_http" => new(WindowsConditionField.RpcProtocol, WindowsComparison.Equal, "Http"),
        "ncalrpc" => new(WindowsConditionField.RpcProtocol, WindowsComparison.Equal, "LocalRpc"),
        _ => new(WindowsConditionField.RpcProtocol, WindowsComparison.NotEqual, "LocalRpc"),
    };

    private sealed record MappedSid(WindowsCondition Condition, string Text);
}
