namespace Purplex.Agent.Core.Applying;

/// <summary>
/// LDAP 적용의 일에 따라 실패 사유 자리와 경고 자리를 켜고 끈다(LDAP-001 BR-74, PORTAL-004 BR-12).
/// <see cref="ApplyTracker"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class ApplyReasonBoard
{
    private readonly StatusReasons _reasons;
    private bool _writeFailedSincePending;

    // 다시 보내기가 스스로 남긴 것만 다시 보내기의 확인이 지운다(AGT-002 BR-9).
    private string? _resendReason;
    private bool _warningByResend;

    public ApplyReasonBoard(StatusReasons reasons)
    {
        _reasons = reasons;
    }

    /// <summary>배포·파일 변경·시작이 켠 실패 사유가 있다. 다시 보내기의 실패는 이를 덮지 않는다.</summary>
    public bool HoldsEarlierFailure =>
        _reasons.Get(StatusReasonSlot.RulesNotApplied) is { } reason && !string.Equals(reason, _resendReason, StringComparison.Ordinal);

    /// <summary>새 문서를 쓰지 못했다. 되돌림 쓰기가 실패해도 앞선 사유는 덮어쓰지 않는다(LDAP-001 BR-17).</summary>
    public void WriteFailed(string detail, ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.Rollback && _reasons.Get(StatusReasonSlot.RulesNotApplied) is not null)
        {
            return;
        }

        // 이 사유는 실패 뒤에 쓴 문서가 확인될 때만 지운다. 앞서 쓴 대기 문서의 확인은 실패한 문서를 대신하지 못한다.
        _writeFailedSincePending = true;
        SetFailure(ApplyReasonTexts.NotApplied(detail), origin);
    }

    public void NewDocumentWritten(ApplyOrigin origin)
    {
        if (origin != ApplyOrigin.Rollback)
        {
            _writeFailedSincePending = false;
            ClearWaiting();
        }

        // 규칙 파일로 만든 문서를 썼으므로 "다른 규칙으로 시작했습니다"는 더는 사실이 아니다.
        if (origin is ApplyOrigin.PortalDeploy or ApplyOrigin.OperatorEdit)
        {
            _reasons.Clear(StatusReasonSlot.RulesFileInvalid);
        }
    }

    /// <summary>갱신의 첫 다시 쓰기. 되돌림과 다시 보내기는 앞서 켠 no_response를 덮지 않는다.</summary>
    public void FirstRewrite(ApplyOrigin origin)
    {
        if (origin is ApplyOrigin.Rollback or ApplyOrigin.SidRefresh
            && _reasons.Get(StatusReasonSlot.RulesApplyWarning) == ApplyWarningTexts.NoResponse)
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

        ClearWarningOf(origin);
        if (!_writeFailedSincePending && !(origin == ApplyOrigin.SidRefresh && HoldsEarlierFailure))
        {
            _reasons.Clear(StatusReasonSlot.RulesNotApplied);
        }
    }

    public void Mismatched(ulong sequence, ApplyOrigin origin)
    {
        ClearWarningOf(origin);
        SetFailure(ApplyReasonTexts.Mismatch(sequence), origin);
    }

    public void Rejected(string reasonText, ApplyOrigin origin)
    {
        ClearWarningOf(origin);
        if (origin != ApplyOrigin.Rollback || _reasons.Get(StatusReasonSlot.RulesNotApplied) is null)
        {
            SetFailure(reasonText, origin);
        }
    }

    public void NoResponse(ApplyOrigin origin)
    {
        if ((origin == ApplyOrigin.Rollback && _reasons.Get(StatusReasonSlot.RulesNotApplied) is not null)
            || (origin == ApplyOrigin.SidRefresh && HoldsEarlierFailure))
        {
            ClearWaiting();
            return;
        }

        // 이미 켜진 no_response를 되돌림이나 다시 보내기가 또 켜도 처음 켠 쪽을 그대로 둔다.
        var alreadyOn = _reasons.Get(StatusReasonSlot.RulesApplyWarning) == ApplyWarningTexts.NoResponse;
        if (!alreadyOn || origin is not (ApplyOrigin.Rollback or ApplyOrigin.SidRefresh))
        {
            _warningByResend = origin == ApplyOrigin.SidRefresh;
        }

        _reasons.Set(StatusReasonSlot.RulesApplyWarning, ApplyWarningTexts.NoResponse);
    }

    private void SetFailure(string text, ApplyOrigin origin)
    {
        if (origin == ApplyOrigin.SidRefresh && HoldsEarlierFailure)
        {
            return;
        }

        _resendReason = origin == ApplyOrigin.SidRefresh ? text : null;
        _reasons.Set(StatusReasonSlot.RulesNotApplied, text);
    }

    // 다시 보내기의 일은 자기가 켠 경고와 기다림만 끝낸다.
    private void ClearWarningOf(ApplyOrigin origin)
    {
        if (origin != ApplyOrigin.SidRefresh || _warningByResend)
        {
            _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
            _warningByResend = false;
        }
        else
        {
            ClearWaiting();
        }
    }

    private void ClearWaiting()
    {
        if (_reasons.Get(StatusReasonSlot.RulesApplyWarning) == ApplyWarningTexts.Waiting)
        {
            _reasons.Clear(StatusReasonSlot.RulesApplyWarning);
        }
    }
}
