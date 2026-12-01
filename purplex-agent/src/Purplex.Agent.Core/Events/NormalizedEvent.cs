using Purplex.Agent.Core.Enrichment;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 정규화를 마친 이벤트. Status는 보호 시작·해제 이벤트에만 붙는다.
/// RPC 이벤트는 <see cref="RpcSource"/>에 원본을 담고, <see cref="Source"/>에는 두 종류가 함께 가진 값만 옮긴다.
/// </summary>
public sealed record NormalizedEvent(LdapEventEntry Source, string AgentId, int EventNumber, string Verdict)
{
    public StatusAttachment? Status { get; init; }

    public EventOrigin Origin { get; init; } = EventOrigin.Ldap;

    public RpcEventEntry? RpcSource { get; init; }

    /// <summary>메모리 큐에 넣을 때 한 번 정한다. WAL에서 다시 보낼 때도 같은 값을 써야 Collector가 중복을 가려낸다(PIPE-001 BR-1).</summary>
    public string MessageId { get; init; } = string.Empty;

    /// <summary>AD 보강 값. 보강하지 않았으면 null(PIPE-001 BR-55).</summary>
    public DirectoryDetails? Directory { get; init; }
}
