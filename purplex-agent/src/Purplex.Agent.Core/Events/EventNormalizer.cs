namespace Purplex.Agent.Core.Events;

/// <summary>Operation을 이벤트 번호로, Action을 block/allow로 바꾸고 AgentId를 붙인다(BR-82).</summary>
public static class EventNormalizer
{
    public static NormalizedEvent Normalize(LdapEventEntry entry, string agentId)
    {
        return new NormalizedEvent(entry, agentId, EventOperations.NumberOf(entry.Operation), VerdictOf(entry.Action));
    }

    /// <summary>RPC 번호는 LDAP과 겹치지 않는 513~518이다(RPC-001 BR-35, 518은 RPC-003 BR-74).</summary>
    public static NormalizedEvent Normalize(RpcEventEntry entry, string agentId)
    {
        return new NormalizedEvent(CommonFields(entry), agentId, RpcOperationNumbers.Of(entry.Operation), VerdictOf(entry.Action))
        {
            Origin = EventOrigin.Rpc,
            RpcSource = entry,
        };
    }

    private static string VerdictOf(string action) => action switch
    {
        "Blocked" => "block",
        "Allowed" => "allow",
        var other => other,
    };

    // Source는 LDAP 줄 형식이라 RPC 줄과 겹치는 값만 옮긴다. RPC 전용 값은 RpcSource로 읽는다.
    private static LdapEventEntry CommonFields(RpcEventEntry entry) => new()
    {
        Operation = entry.Operation,
        User = entry.User,
        Action = entry.Action,
        MatchedRuleName = entry.MatchedRuleName,
        RulesetHash = entry.RulesetHash,
        DocumentHash = entry.DocumentHash,
        ConfigSequence = entry.ConfigSequence,
        RuleCount = entry.RuleCount,
        Reason = entry.Reason,
        NativeEventId = entry.NativeEventId,
        Timestamp = entry.Timestamp,
    };
}
