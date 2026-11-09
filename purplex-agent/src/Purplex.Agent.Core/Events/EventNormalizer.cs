namespace Purplex.Agent.Core.Events;

/// <summary>Operation을 이벤트 번호로, Action을 block/allow로 바꾸고 AgentId를 붙인다(BR-82).</summary>
public static class EventNormalizer
{
    public static NormalizedEvent Normalize(LdapEventEntry entry, string agentId)
    {
        var verdict = entry.Action switch
        {
            "Blocked" => "block",
            "Allowed" => "allow",
            var other => other,
        };
        return new NormalizedEvent(entry, agentId, EventOperations.NumberOf(entry.Operation), verdict);
    }
}
