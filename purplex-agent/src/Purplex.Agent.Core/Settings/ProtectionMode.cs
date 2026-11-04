namespace Purplex.Agent.Core.Settings;

/// <summary>보호할 대상. 이름이 곧 설정 값의 허용 목록이다.</summary>
public enum ProtectionMode
{
    Ldap,
    Rpc,
    Both,
}
