namespace Purplex.Agent.Core.Applying;

/// <summary>
/// LDAP 적용의 일에 따라 실패 사유 자리와 경고 자리를 켜고 끈다(LDAP-001 BR-74, PORTAL-004 BR-12).
/// <see cref="ApplyTracker"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class ApplyReasonBoard
{
    private readonly StatusReasons _reasons;
    private bool _writeFailedSincePending;

    public ApplyReasonBoard(StatusReasons reasons)
    {
        _reasons = reasons;
    }

    /// <summary>새 문서를 쓰지 못했다. 되돌림 쓰기가 실패해도 앞선 사유는 덮어쓰지 않는다(LDAP-001 BR-17).</summary>
    public void WriteFailed(string detail, ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback && _reasons.Get(StatusReasonSlot.RulesNotApplied) is not null)
        {
            return;
        }

        // 이 사유는 실패 뒤에 쓴 문서가 확인될 때만 지운다. 앞서 쓴 대기 문서의 확인은 실패한 문서를 대신하지 못한다.
        _writeFailedSincePending = true;
        _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(detail));
    }

    public void NewDocumentWritten(ApplyOrigin origin)
    {
        if (origin != ApplyOrigin.Rollback)
        {
            _writeFailedSincePending = false;
            ClearWaiting();
        }
    }

    /// <summary>갱신의 첫 다시 쓰기. 되돌림 갱신은 앞서 켠 no_response를 덮지 않는다.</summary>
    public void FirstRewrite(ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback && _reasons.Get(StatusReasonSlot.RulesApplyWarning) == ApplyWarningTexts.NoResponse)
        {
            return;
        }

        _reasons.Set(StatusReasonSlot.RulesApplyWarning, ApplyWarningTexts.Waiting);
    }

    /// <summary>되돌림 문서의 확인은 no_response와 실패 사유를 남긴다. 기다림만 끝난다.</summary>
    public void Confirmed(ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback)
        {
            ClearWaiting();
            return;
        }

        _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
        if (!_writeFailedSincePending)
        {
            _reasons.Clear(StatusReasonSlot.RulesNotApplied);
        }
    }

    public void Mismatched(ulong sequence)
    {
        _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
        _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.Mismatch(sequence));
    }

    public void Rejected(string reasonText, ApplyOrigin origin)
    {
        _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
        if (origin != ApplyOrigin.Rollback || _reasons.Get(StatusReasonSlot.RulesNotApplied) is null)
        {
            _reasons.Set(StatusReasonSlot.RulesNotApplied, reasonText);
        }
    }

    public void NoResponse(ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback && _reasons.Get(StatusReasonSlot.RulesNotApplied) is not null)
        {
            ClearWaiting();
            return;
        }

        _reasons.Set(StatusReasonSlot.RulesApplyWarning, ApplyWarningTexts.NoResponse);
    }

    private void ClearWaiting()
    {
        if (_reasons.Get(StatusReasonSlot.RulesApplyWarning) == ApplyWarningTexts.Waiting)
        {
            _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
        }
    }
}
