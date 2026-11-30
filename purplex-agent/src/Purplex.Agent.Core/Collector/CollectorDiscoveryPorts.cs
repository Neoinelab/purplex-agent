using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Collector;

/// <summary>GetClusterMembers 응답의 구성원 하나. 검사(BR-37) 전의 값이다.</summary>
public sealed record ClusterMemberEntry(string NodeId, string Ip, int GrpcPort);

/// <summary>Collector에게 묻기의 결과. Members가 null이면 Failure가 원인(C1~C4, C7, C8)이다.</summary>
public sealed record CollectorMemberAnswer(IReadOnlyList<ClusterMemberEntry>? Members, string? Failure);

/// <summary>GetClusterMembers 포트(Communication이 구현). 시간 제한 5,000ms는 부르는 쪽(Core)이 토큰과 시계로 잰다.</summary>
public interface ICollectorMemberSource
{
    Task<CollectorMemberAnswer> AskAsync(string address, CancellationToken cancellationToken);
}

/// <summary>포털 목록 묻기의 결과. Succeeded가 거짓이면 실패, 참이고 Nodes가 비면 실행 중 0개다.</summary>
public sealed record PortalCollectorAnswer(bool Succeeded, IReadOnlyList<CollectorNode> Nodes);

/// <summary>포털 REST 목록 묻기 포트(Service가 PORTAL-003 코드로 구현하고 L313~L317을 남긴다).</summary>
public interface IPortalCollectorSource
{
    Task<PortalCollectorAnswer> AskAsync(CancellationToken cancellationToken);
}

/// <summary>채널별 비상 주소(LdapCollectorUrls, RpcCollectorUrls).</summary>
public sealed record CollectorFallbacks(IReadOnlyList<string> Ldap, IReadOnlyList<string> Rpc)
{
    public IReadOnlyList<string> Of(CollectorChannel channel) => channel == CollectorChannel.Ldap ? Ldap : Rpc;
}

public sealed record CollectorDiscoverySources(IPortalCollectorSource Portal, ICollectorMemberSource Members);

public sealed record CollectorDiscoveryOptions(CollectorFallbacks Fallbacks, bool Tls);

public sealed record CollectorDiscoveryRuntime(FoundCollectors Found, TimeProvider Clock, IAgentLog Log);
