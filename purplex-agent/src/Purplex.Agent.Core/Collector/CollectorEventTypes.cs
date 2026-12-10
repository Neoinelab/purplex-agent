using System.Collections.Frozen;

namespace Purplex.Agent.Core.Collector;

/// <summary>Operation → event_type 표(COLL-001 BR-21). 대소문자까지 그대로 비교한다. RPC는 허용·차단 모두 RPC_CALL이다.</summary>
public static class CollectorEventTypes
{
    private static readonly FrozenDictionary<string, string> Management = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["config_updated"] = "CONFIG_UPDATED",
        ["config_rejected"] = "CONFIG_REJECTED",
        ["protection_added"] = "PROTECTION_ADDED",
        ["protection_removed"] = "PROTECTION_REMOVED",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, string> LdapRequests = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["search"] = "LDAP_SEARCH_CALL",
        ["add"] = "LDAP_ADD_CALL",
        ["delete"] = "LDAP_DELETE_CALL",
        ["modify"] = "LDAP_MODIFY_CALL",
        ["modifydn"] = "LDAP_MODIFYDN_CALL",
        ["compare"] = "LDAP_COMPARE_CALL",
        ["extended"] = "LDAP_EXTENDED_CALL",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // 누적 수 보고는 메시지에 값을 담을 자리가 없어 보내지 않는다(BR-85).
    public static bool IsSent(string operation) => operation != "dll_counters";

    // 읽기 단계가 모르는 Operation을 이미 버리므로 표에 없는 값은 오지 않는다. 와도 버리지 않고 글자를 그대로 보낸다.
    internal static string Of(CollectorChannel channel, string operation)
    {
        if (Management.TryGetValue(operation, out var management))
        {
            return management;
        }

        if (channel == CollectorChannel.Rpc)
        {
            return operation == "call" ? "RPC_CALL" : operation;
        }

        return LdapRequests.TryGetValue(operation, out var request) ? request : operation;
    }
}
