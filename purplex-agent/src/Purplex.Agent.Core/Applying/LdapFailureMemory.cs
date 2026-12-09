namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 마지막 실패(메모리)와 남겨 두는 기록(저장)을 함께 관리한다(PORTAL-004 BR-29~BR-31).
/// <see cref="ApplyTracker"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class LdapFailureMemory
{
    private readonly INotAppliedStore? _store;
    private NotAppliedRecord? _stored;
    private bool _byResend;

    public LdapFailureMemory(INotAppliedStore? store)
    {
        _store = store;
        _stored = store?.Load();
        Latest = _stored;
    }

    public NotAppliedRecord? Latest { get; private set; }

    private bool HoldsEarlierRecord => Latest is not null && !_byResend;

    /// <summary>거부·응답 없음. 포털 배포, 운영자 편집, 다시 보내기의 실패는 되돌리므로 저장한다.</summary>
    public void Failed(NotAppliedRecord record, ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.SidRefresh && HoldsEarlierRecord)
        {
            return;
        }

        Remember(record, origin);
        if (origin is ApplyOrigin.PortalDeploy or ApplyOrigin.OperatorEdit or ApplyOrigin.SidRefresh)
        {
            _stored = record;
            _store?.Save(record);
        }
    }

    /// <summary>불일치는 되돌리지 않으므로 메모리에만 둔다.</summary>
    public void Mismatched(NotAppliedRecord record, ApplyOrigin origin)
    {
        if (origin != ApplyOrigin.SidRefresh || !HoldsEarlierRecord)
        {
            Remember(record, origin);
        }
    }

    /// <summary>시작 문서의 확인은 저장한 기록을 남긴다. 다시 시작할 때마다 기록이 사라지면 안 되기 때문이다(BR-30).</summary>
    public void Confirmed(ApplyOrigin origin)
    {
        switch (origin)
        {
            case ApplyOrigin.Startup:
                Latest = _stored;
                break;
            case ApplyOrigin.PortalDeploy or ApplyOrigin.OperatorEdit:
            case ApplyOrigin.SidRefresh when _byResend:
                Latest = null;
                _stored = null;
                _byResend = false;
                _store?.Clear();
                break;
        }
    }

    // 되돌림 문서의 실패는 되돌리게 한 앞선 실패를 가리지 않는다.
    private void Remember(NotAppliedRecord record, ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback && Latest is not null)
        {
            return;
        }

        Latest = record;
        _byResend = origin == ApplyOrigin.SidRefresh;
    }
}
