namespace Purplex.Agent.Core.Startup;

/// <summary>새 주입 경로가 쓰는 협력자 셋. 시도, 크래시 방지 표시, 보고 대기.</summary>
public sealed record NewPathPorts(IInjectionAttempt Attempt, CrashMarkerKeeper Marker, ProtectionWaiter Waiter)
{
    public LsassInjectionCoordinator? Coordinator { get; init; }
}

/// <summary>
/// LSASS에 DLL이 없을 때의 경로(BR-38, BR-42~44, BR-48, BR-51). 표시를 확인한 뒤 총 3번, 5초 간격으로 시도하고
/// 성공하면 protection_added를 기다린다. 시도 한 번 안의 순서는 <see cref="IInjectionAttempt"/> 구현이 지킨다.
/// </summary>
public sealed class NewInjectionPath
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly NewPathPorts _ports;
    private readonly PathServices _services;

    public NewInjectionPath(NewPathPorts ports, PathServices services)
    {
        _ports = ports;
        _services = services;
    }

    /// <summary>표시 확인과 재시도까지 하고, 주입 시도가 성공했을 때만 true를 돌려준다.</summary>
    public async Task<bool> InjectAsync(InjectionRequest request, CancellationToken cancellationToken)
    {
        // 중지 요청 뒤에는 표시 값을 늘리지도 주입하지도 않는다(BR-59).
        cancellationToken.ThrowIfCancellationRequested();
        _services.Journal?.Target(request.ProcessId);
        if (SkipBecauseProtected(request))
        {
            _ports.Coordinator?.Skip("ldap");
            return false;
        }

        using var lease = _ports.Coordinator is { } coordinator
            ? await coordinator.EnterAsync("ldap", cancellationToken).ConfigureAwait(false)
            : null;
        var blocked = lease is null ? _ports.Marker.BeginInjection() : lease.BlockedReason;
        if (blocked is not null)
        {
            Skip(blocked);
            return false;
        }

        var allCertain = true;
        AttemptResult last = AttemptResult.Success;
        for (var number = 1; number <= MaxAttempts; number++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Settle(lease, allCertain);
                cancellationToken.ThrowIfCancellationRequested();
            }

            _services.Journal?.AttemptStarted();
            _ports.Waiter.BeginAttempt();
            last = _ports.Attempt.Run(request);
            if (last.Succeeded)
            {
                lease?.Complete(certainFailure: false);
                return true;
            }

            allCertain &= last.IsCertainFailure;
            _services.Log.Warning($"DLL 주입 시도 {number}/{MaxAttempts} 실패 (단계 {last.Step}, 오류 {last.ErrorCode})");
            if (number < MaxAttempts && !await WaitBeforeRetryAsync(cancellationToken).ConfigureAwait(false))
            {
                Settle(lease, allCertain);
                return false;
            }
        }

        var cause = InjectionReasons.InjectionFailed(last);
        _services.SetInjectionReason(cause);
        _services.Journal?.Fail(cause);
        Settle(lease, allCertain);
        return false;
    }

    /// <summary>
    /// 지금까지의 시도가 모두 확실한 실패면 표시를 되돌린다. 재시도 중에 멈출 때도 부르지 않으면 표시가 쌓여
    /// LSASS가 죽은 적이 없는데도 다음 시작이 크래시 반복으로 보고 주입을 건너뛴다(BR-48).
    /// </summary>
    private void Settle(LsassInjectionLease? lease, bool allCertain)
    {
        lease?.Complete(allCertain);
        if (allCertain && lease is null)
        {
            _ports.Marker.RevertToBefore();
        }
    }

    /// <summary>표시를 쓰기 전에 보호 여부를 보고, 보호 프로세스이면 사유와 경고만 남기고 건너뛴다(LDAP-004 BR-8, BR-9).</summary>
    private bool SkipBecauseProtected(InjectionRequest request)
    {
        var read = _ports.Attempt.ReadProtection(request);
        if (read.IsProtected is true)
        {
            Skip(InjectionReasons.ProtectedTarget);
            _services.Log.Warning(InjectionReasons.ProtectedWarning);
            return true;
        }

        if (read.IsProtected is null)
        {
            _services.Log.Warning(InjectionReasons.ProtectionUnknownWarning(read.ErrorCode));
        }

        return false;
    }

    private void Skip(string cause)
    {
        _services.SetInjectionReason(cause);
        _services.Journal?.Skip(cause);
    }

    /// <summary>주입하고 성공하면 protection_added를 30초 기다린다. 주입 시도의 성공 여부를 돌려준다.</summary>
    public async Task<bool> RunAsync(InjectionRequest request, CancellationToken cancellationToken)
    {
        if (!await InjectAsync(request, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await _ports.Waiter.WaitForProtectionAddedAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>5초를 기다린다. 서비스가 멈추는 중이면 false이고 재시도하지 않는다(BR-59).</summary>
    private async Task<bool> WaitBeforeRetryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(RetryDelay, _services.Clock, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
