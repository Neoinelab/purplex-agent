using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Collector;

/// <summary>메시지 크기 상한(COLL-001 BR-32). 넘는 메시지를 보내면 Collector가 받기 상한으로 스트림을 끊어 모든 노드가 실패한다.</summary>
public static class CollectorMessageLimit
{
    public const int MaxBytes = 4194304;

    public static string? Violation(long size) =>
        size > MaxBytes ? $"메시지가 상한 {MaxBytes.ToString(CultureInfo.InvariantCulture)}바이트를 넘음 ({size.ToString(CultureInfo.InvariantCulture)}바이트)" : null;
}

/// <summary>노드 → 주소(COLL-001 BR-34). 같은 노드는 방식·호스트(소문자)·포트가 같은 주소 하나로 적는다.</summary>
public static class CollectorNodeAddress
{
    public static string Of(CollectorNode node, bool tls)
    {
        ArgumentNullException.ThrowIfNull(node);
        var host = node.Ip.Trim().ToLowerInvariant();
        if (IPAddress.TryParse(host, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            host = $"[{host}]";
        }

        return $"{(tls ? Uri.UriSchemeHttps : Uri.UriSchemeHttp)}://{host}:{node.GrpcPort.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>설정에 적은 주소(끝의 / 허용)를 <see cref="Of"/>와 같은 꼴로 적는다. 읽지 못하면 글자 그대로다.</summary>
    public static string Canonical(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url;
        }

        return $"{uri.Scheme}://{uri.Host.ToLowerInvariant()}:{uri.Port.ToString(CultureInfo.InvariantCulture)}";
    }
}

/// <summary>채널 하나의 전송 대상: 찾은 목록 → 그 채널의 비상 주소 → 빈 목록(COLL-001 BR-33).</summary>
public static class CollectorTargetChoice
{
    public static IReadOnlyList<string> Choose(IReadOnlyList<CollectorNode> found, IReadOnlyList<string> fallback, bool tls)
    {
        ArgumentNullException.ThrowIfNull(found);
        ArgumentNullException.ThrowIfNull(fallback);
        if (found.Count > 0)
        {
            return [.. found.Select(node => CollectorNodeAddress.Of(node, tls))];
        }

        return [.. fallback.Select(CollectorNodeAddress.Canonical)];
    }
}

/// <summary>ClusterDiscoveryIntervalSec → 다시 묻는 주기(COLL-001 BR-35). 0 이하는 다시 묻지 않고, 1~4는 경고 없이 5초다.</summary>
public static class CollectorRefreshPeriod
{
    private const int MinimumSeconds = 5;

    public static TimeSpan? Of(int seconds) => seconds <= 0 ? null : TimeSpan.FromSeconds(Math.Max(seconds, MinimumSeconds));
}
