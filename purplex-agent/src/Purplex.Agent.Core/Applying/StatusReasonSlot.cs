namespace Purplex.Agent.Core.Applying;

/// <summary>상태를 fail이나 warn으로 만드는 사유의 자리. 자리마다 사유 하나만 둔다.</summary>
public enum StatusReasonSlot
{
    // LSASS 없음과 445 포트는 판정이 켜는 맨 앞 두 자리다(HEALTH-001 BR-1).
    LsassMissing,
    Port445,

    // 순서가 곧 상태 사유가 이어 붙는 순서다(FR-HEALTH-02). 주입 사유가 규칙 파일 사유보다 앞이고, LDAP 사유가 RPC 사유보다 앞이다.
    Injection,
    RulesFileInvalid,
    RulesNotApplied,
    // LDAP 규칙 적용 경고와 그룹 SID 조회 실패. 이 두 자리만 경고 사유이고 나머지는 실패 사유다(PORTAL-004 BR-10, AGT-002 BR-19).
    RulesApplyWarning,
    LdapGroupSid,
    RpcRulesFileInvalid,
    RpcRulesNotApplied,
    PlatformFilters,

    // Collector 전송 사유는 내장 필터 다음, 포털 연결 앞이다(COLL-001 BR-57).
    LdapCollector,
    RpcCollector,
    PortalConnection,

    // 큐 실패는 포털 연결 다음, WAL 못 보낸 수 앞이다(HEALTH-001 BR-1).
    LdapQueueFailure,
    RpcQueueFailure,

    // WAL 못 보낸 수 사유는 큐 실패 다음이다(PIPE-001 BR-38).
    WalBacklog,

    // 버퍼 가득 참은 WAL 적체 다음, RPC 주입 상태 앞이다(HEALTH-001 BR-1).
    LdapQueueFull,
    RpcQueueFull,

    RpcInjectionStatusUnknown,
    RpcNotInjected,
}
