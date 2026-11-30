namespace Purplex.Agent.Core.Applying;

/// <summary>상태를 fail로 만드는 사유의 자리. 자리마다 사유 하나만 둔다.</summary>
public enum StatusReasonSlot
{
    // 순서가 곧 상태 사유가 이어 붙는 순서다(FR-HEALTH-02). 주입 사유가 규칙 파일 사유보다 앞이고, LDAP 사유가 RPC 사유보다 앞이다.
    Injection,
    RulesFileInvalid,
    RulesNotApplied,
    RpcRulesFileInvalid,
    RpcRulesNotApplied,
    PlatformFilters,
    PortalConnection,
    RpcInjectionStatusUnknown,
    RpcNotInjected,
}
