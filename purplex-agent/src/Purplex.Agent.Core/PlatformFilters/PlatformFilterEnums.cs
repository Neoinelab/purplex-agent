namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>필터 줄의 종류. 판정 필터는 허용·차단, 기록 필터는 감사다.</summary>
public enum PlatformFilterKind
{
    Allow,
    Block,
    Audit,
}

/// <summary>Windows 필터가 맞았을 때의 동작.</summary>
public enum PlatformFilterAction
{
    Permit,
    Block,
}

/// <summary>필터를 두는 하위 계층. 우리 하위 계층과 Windows의 RPC 감사 하위 계층 둘뿐이다.</summary>
public enum PlatformSublayer
{
    Own,
    RpcAudit,
}

/// <summary>규칙을 필터로 만들지 않은 이유.</summary>
public enum SkipReason
{
    Opnum,
    NoCondition,
}

/// <summary>Windows 필터 조건의 대상.</summary>
public enum WindowsConditionField
{
    InterfaceUuid,
    Opnum,
    RemoteAddressV4,
    RemoteAddressV6,
    RpcProtocol,
    RemoteUserToken,
}

/// <summary>Windows 필터 조건의 비교 방식.</summary>
public enum WindowsComparison
{
    Equal,
    NotEqual,
    InRange,
    GrantsAccess,
}

/// <summary>Windows 필터 엔진 연산의 단계. 실패를 알릴 때 단계 이름을 함께 적는다.</summary>
public enum PlatformFilterStep
{
    OpenEngine,
    BeginTransaction,
    CreateProvider,
    CreateSublayer,
    DeleteOldFilters,
    AddFilter,
    Commit,
    DeleteSublayer,
    DeleteProvider,
    ReadFilters,
    OpnumProbe,
}
