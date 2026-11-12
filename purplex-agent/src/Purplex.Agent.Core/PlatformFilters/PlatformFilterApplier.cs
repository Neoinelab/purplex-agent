namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 계획을 Windows 엔진에 적용하거나 우리 필터를 지우고 결과를 보고한다(BR-15·BR-17·BR-20·BR-36).
/// opnum 판별은 프로세스마다 한 번만 하고, 판별 실패(엔진 열기 포함)는 기억하지 않고 다음 처리에서 다시 판별한다. 호출하는 쪽이 잠금으로 하나씩 부른다.
/// </summary>
public sealed class PlatformFilterApplier
{
    private readonly IPlatformFilterEngine _engine;
    private readonly IAuditPolicyReader _audit;
    private readonly PlatformFilterReporter _reporter;
    private bool? _opnumSupport;

    public PlatformFilterApplier(IPlatformFilterEngine engine, IAuditPolicyReader audit, PlatformFilterReporter reporter)
    {
        _engine = engine;
        _audit = audit;
        _reporter = reporter;
    }

    /// <summary>성공하면 참. 실패하면 보고하고 거짓이며 Windows의 이전 필터는 그대로다.</summary>
    public bool Apply(IReadOnlyList<CanonicalRule> rules, string hash)
    {
        if (!TryOpnumSupport(out var accepts))
        {
            return false;
        }

        var plan = PlatformFilterPlanner.Build(rules, accepts);
        var applied = _engine.Apply(plan);
        if (!applied.Succeeded)
        {
            _reporter.ApplyFailed(applied.Failure!.Value);
            return false;
        }

        _reporter.Applied(plan, hash);
        if (plan.Audits.Count > 0)
        {
            _reporter.AuditPolicy(_audit.ReadRpcEvents());
        }

        return true;
    }

    /// <summary>우리 필터만 지운다(BR-20). 원인은 로그 L4의 <c>파일 없음</c>·<c>규칙 없음</c>·<c>보호 모드 Ldap</c>.</summary>
    public bool ClearOwnFilters(string cause)
    {
        var removed = _engine.RemoveOwnFilters();
        if (!removed.Succeeded)
        {
            _reporter.ClearFailed(removed.Failure!.Value);
            return false;
        }

        _reporter.Cleared(cause, removed.Value!);
        return true;
    }

    /// <summary>읽지 못했거나 올바르지 않은 파일을 보고한다. Windows는 건드리지 않는다(BR-21).</summary>
    public void Reject(PlatformFileLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        if (load.State == PlatformFileState.Unreadable)
        {
            _reporter.Unreadable(load.Message);
        }
        else
        {
            _reporter.Invalid(load.Errors);
        }
    }

    /// <summary>정규화 문서가 기대와 다른 모양일 때(BR-3). 검증 실패와 같게 다룬다.</summary>
    public void RejectDocument(string location) => _reporter.Invalid([$"정규화 문서를 읽지 못했습니다 ({location})"]);

    private bool TryOpnumSupport(out bool accepts)
    {
        accepts = _opnumSupport ?? false;
        if (_opnumSupport is not null)
        {
            return true;
        }

        var probe = _engine.ProbeOpnumSupport();
        if (!probe.Succeeded)
        {
            _reporter.ApplyFailed(probe.Failure!.Value);
            return false;
        }

        // 판별에 성공한 결과(받음·받지 않음)는 기억한다. 판별 실패는 위에서 돌아가므로 기억하지 않고 다음 처리에서 다시 판별한다(BR-17).
        _opnumSupport = probe.Value!.Accepted;
        accepts = probe.Value.Accepted;
        return true;
    }
}
