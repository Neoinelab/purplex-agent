using System.Globalization;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 노드 검사(COLL-001 BR-37·BR-84). 포털 목록과 GetClusterMembers 구성원 모두 이 검사를 거친다.
/// ip가 IPv4·IPv6 주소나 호스트 이름이고 포트가 1~65535인 노드만 쓰고, 나머지는 L413을 남긴다.
/// </summary>
internal static class CollectorMemberCheck
{
    private const string NoIp = "ip 없음";
    private const string NotAddress = "ip가 주소가 아님";
    private const string BadPort = "grpc_port가 1~65535가 아님";

    public static IReadOnlyList<CollectorNode> Usable(IReadOnlyList<ClusterMemberEntry> members, IAgentLog log) =>
        Usable([.. members.Select(member => new CollectorNode(member.NodeId, member.Ip, member.GrpcPort))], log);

    public static IReadOnlyList<CollectorNode> Usable(IReadOnlyList<CollectorNode> nodes, IAgentLog log)
    {
        var usable = new List<CollectorNode>(nodes.Count);
        for (var index = 0; index < nodes.Count; index++)
        {
            var node = nodes[index];
            if (Problem(node) is { } problem)
            {
                log.Warning(CollectorLogText.MemberSkipped(index + 1, node.Id, problem));
            }
            else
            {
                usable.Add(node with { Ip = node.Ip.Trim() });
            }
        }

        return usable;
    }

    /// <summary>L411에 적는 "ip:grpc_port".</summary>
    public static string Describe(CollectorNode node) =>
        CollectorCause.Tidy($"{node.Ip}:{node.GrpcPort.ToString(CultureInfo.InvariantCulture)}");

    private static string? Problem(CollectorNode node)
    {
        if (string.IsNullOrWhiteSpace(node.Ip))
        {
            return NoIp;
        }

        if (node.GrpcPort is < 1 or > 65535)
        {
            return BadPort;
        }

        return IsAddress(node with { Ip = node.Ip.Trim() }) ? null : NotAddress;
    }

    // 주소를 만들 수 없는 ip(예 "10.0.80.11:3030", 공백이 든 값)는 연결을 만들 때 예외가 나므로 읽을 때 걸러낸다(BR-84).
    private static bool IsAddress(CollectorNode node) =>
        Uri.CheckHostName(node.Ip) != UriHostNameType.Unknown
        && Uri.TryCreate(CollectorNodeAddress.Of(node, tls: false), UriKind.Absolute, out _);
}
