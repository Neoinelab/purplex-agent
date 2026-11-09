namespace Purplex.Agent.Core.Events;

/// <summary>정규화를 마친 이벤트. Status는 보호 시작·해제 이벤트에만 붙는다.</summary>
public sealed record NormalizedEvent(LdapEventEntry Source, string AgentId, int EventNumber, string Verdict)
{
    public StatusAttachment? Status { get; init; }
}
