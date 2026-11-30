namespace Purplex.Agent.Core.Portal;

/// <summary>메시지 종류 하나. Sender는 먼저 보내는 쪽(agent·portal), OwnerSpec은 처리를 맡는 스펙이다.</summary>
public sealed record PortalMessageTypeInfo(string Name, string Sender, string OwnerSpec);

/// <summary>에이전트가 아는 메시지 종류 14개(BR-34). contracts/portal-ws/message-types.tsv와 같아야 한다.</summary>
public static class PortalMessageTypes
{
    public const string Register = "register";
    public const string Unregister = "unregister";
    public const string Heartbeat = "heartbeat";
    public const string Health = "health";

    private const string Agent = "agent";
    private const string Portal = "portal";
    private const string Own = "PORTAL-001";
    private const string Rules = "PORTAL-002";
    private const string Logs = "PORTAL-003";

    public static IReadOnlyList<PortalMessageTypeInfo> All { get; } =
    [
        new(Register, Agent, Own),
        new(Unregister, Agent, Own),
        new(Heartbeat, Agent, Own),
        new(Health, Portal, Own),
        new("ldap_config_push", Portal, Rules),
        new("ldap_config_pull", Portal, Rules),
        new("rpc_config_push", Portal, Rules),
        new("rpc_config_pull", Portal, Rules),
        new("log_level_change", Portal, Logs),
        new("log_runtime", Portal, Logs),
        new("log_runtime_stop", Portal, Logs),
        new("log_file_list", Portal, Logs),
        new("log_file_download", Portal, Logs),
        new("log_runtime_appended", Agent, Logs),
    ];

    /// <summary>뒤 스펙이 처리를 붙일 수 있는 종류. 포털이 먼저 보내고 PORTAL-001이 맡지 않는 9개다.</summary>
    public static bool IsAttachable(string name) =>
        All.Any(info => info.Name == name && info.Sender == Portal && info.OwnerSpec != Own);
}
