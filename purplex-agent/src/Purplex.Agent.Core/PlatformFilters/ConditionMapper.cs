using System.Globalization;
using System.Net;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>한 규칙의 Windows 조건 목록과 그것을 규칙 표기로 적은 글자(<c>uuid=.. ip=..</c>).</summary>
public sealed record MappedConditions(IReadOnlyList<WindowsCondition> Windows, string Text);

/// <summary>규칙의 match를 Windows 조건으로 옮긴다(BR-7, 4.3절). 순서는 uuid, opnum, ip, protocol, sid.</summary>
public static class ConditionMapper
{
    public static MappedConditions Map(CanonicalMatch match)
    {
        var windows = new List<WindowsCondition>();
        var text = new List<string>();
        if (match.Uuid is { } uuid)
        {
            windows.Add(new(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, uuid));
            text.Add("uuid=" + uuid);
        }

        if (match.Opnum is { } opnum)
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

        if (match.Sid is { } sid)
        {
            windows.Add(new(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, SidDescriptor.Make(sid)));
            text.Add("sid=" + sid);
        }

        return new MappedConditions(windows, string.Join(' ', text));
    }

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
}

/// <summary>sid 조건의 보안 설명자 글자. 그 SID에게만 "필터 맞춤" 권한을 준다(BR-7).</summary>
public static class SidDescriptor
{
    private const string Prefix = "O:SYG:SYD:(A;;CC;;;";

    public static string Make(string sid) => Prefix + sid + ")";

    /// <summary>우리가 만든 모양이면 SID, 아니면 null.</summary>
    public static string? SidOf(string descriptor) =>
        descriptor.StartsWith(Prefix, StringComparison.Ordinal) && descriptor.EndsWith(')') && descriptor.Length > Prefix.Length + 1
            ? descriptor[Prefix.Length..^1]
            : null;
}
