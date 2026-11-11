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
}
