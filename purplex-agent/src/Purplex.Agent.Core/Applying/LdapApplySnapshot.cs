namespace Purplex.Agent.Core.Applying;

/// <summary>결과가 아직 정해지지 않은 갱신의 진행 상황. StartedAt은 처음 쓴 시각이다.</summary>
public sealed record LdapUpdateProgress(int Writes, ulong LastSequence, DateTimeOffset StartedAt)
{
    /// <summary>이전 규칙으로 되돌리는 갱신인지. 그동안에는 새 규칙의 실패가 보여야 한다(PORTAL-004 BR-27).</summary>
    public bool IsRollback { get; init; }
}

/// <summary>LDAP 적용 추적기의 한 순간. 조회의 미적용 항목이 읽는다(PORTAL-004 BR-25).</summary>
public sealed record LdapApplySnapshot
{
    public bool Connected { get; init; }

    public LdapUpdateProgress? InProgress { get; init; }

    public NotAppliedRecord? LastFailure { get; init; }
}
