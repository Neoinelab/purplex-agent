using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>
/// 현재 정보를 다시 확인한 뒤 시도한다. 첫 시도는 어느 후보든 하고, 다시 시도는 정기 조사의 후보만
/// 프로세스 수명마다 모두 3번까지 한다(PORTAL-004 BR-45~BR-48). 여러 작업이 서로 다른 프로세스로 함께 부른다.
/// </summary>
internal sealed class RpcCandidateExecution
{
    private readonly RpcInjectionOptions _options;
    private readonly RpcAttemptJournal _journal;
    private readonly object _gate = new();
    private readonly HashSet<ProcessIdentity> _attempted = [];
    private bool _criticalParticipated;

    public RpcCandidateExecution(RpcInjectionOptions options)
    {
        _options = options;
        _journal = new RpcAttemptJournal(options.Attempts ?? new RpcAttemptLedger(), options.Log);
    }

    public int AttemptedCount
    {
        get
        {
            lock (_gate)
            {
                return _attempted.Count;
            }
        }
    }

    public void FinishInitialDiscovery()
    {
        lock (_gate)
        {
            if (!_criticalParticipated)
            {
                _options.CriticalCoordinator?.Skip("rpc");
            }
        }
    }

    public async Task RunAsync(RpcCandidate candidate, CancellationToken cancellationToken)
    {
        var entry = candidate.Entry;
        if (!_options.Readiness.IsReady || !_options.Target.IncludesProcess(entry.ProcessId))
        {
            return;
        }

        var detail = _options.Processes.ReadDetail(entry.ProcessId, cancellationToken);
        if (!detail.Exists || _options.Target.IsExcludedImage(detail.ImagePath))
        {
            return;
        }

        var classification = ProcessClassifier.Classify(detail, _options.Target.OurDllName);
        var process = new RpcProcess(entry.ImageName, entry.ProcessId);
        WarnIfUninjectable(process, classification, detail.CreationTime);
        if (detail.ImagePath is null)
        {
            return;
        }

        var critical = string.Equals(detail.ImagePath, _options.CriticalImagePath, StringComparison.OrdinalIgnoreCase);
        if (critical && detail.CreationTime is { } criticalCreationTime)
        {
            _options.CriticalCoordinator?.BindCriticalProcess(entry.ProcessId, criticalCreationTime);
        }

        var previous = detail.CreationTime is { } knownTime ? _journal.Find(entry.ProcessId, knownTime) : null;
        if (previous is { Attempts: > 0 } && !(candidate.FromProbe && previous.CanRetry))
        {
            if (candidate.FromProbe && classification == ProcessClass.Missing && !critical)
            {
                _journal.ReportExhausted(process, previous);
            }

            return;
        }

        if (classification == ProcessClass.Injected && critical)
        {
            SetCriticalParticipated(true);
            _options.CriticalCoordinator?.Reconnect("rpc");
            return;
        }

        if (classification != ProcessClass.Missing || detail.CreationTime is not { } creationTime ||
            detail.IsProtected != false || detail.IsWow64 != false || detail.CanReceiveRules != true)
        {
            if (critical)
            {
                _options.CriticalCoordinator?.Skip("rpc");
            }

            return;
        }

        // 다른 작업이 최초 조회를 끝내며 참여를 취소하지 않게 구간에 들어가기 전에 적는다.
        var participatedBefore = critical && SetCriticalParticipated(true);

        using var lease = critical && _options.CriticalCoordinator is { } coordinator
            ? await coordinator.EnterAsync("rpc", cancellationToken).ConfigureAwait(false)
            : null;
        if (lease?.BlockedReason is { } blocked)
        {
            SetCriticalParticipated(participatedBefore);
            _journal.Skipped(new RpcAttemptEnd(process, creationTime, _options.Clock.GetUtcNow()));
            _options.Log.Warning($"RPC 중요 프로세스 주입을 건너뜁니다: {blocked}");
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!_options.Readiness.IsReady)
        {
            return;
        }

        _journal.Starting(process, previous);
        lock (_gate)
        {
            _attempted.Add(new ProcessIdentity(entry.ProcessId, creationTime));
        }

        Attempt(new RpcAttemptEnd(process, creationTime, default) { Critical = critical }, lease);
    }

    /// <summary>바꾸기 전의 값을 돌려준다.</summary>
    private bool SetCriticalParticipated(bool participated)
    {
        lock (_gate)
        {
            var before = _criticalParticipated;
            _criticalParticipated = participated;
            return before;
        }
    }

    // 예외는 결과를 알 수 없는 시도로 적고 작업 경계까지 올린다.
    private void Attempt(RpcAttemptEnd attempt, LsassInjectionLease? lease)
    {
        var processId = (int)attempt.Process.ProcessId;
        AttemptResult result;
        try
        {
            result = _options.Attempt.Run(new InjectionRequest(processId, _options.DllPath) { CreationTime = attempt.CreationTime });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _journal.Ended(attempt with { EndedAt = _options.Clock.GetUtcNow(), ExceptionType = exception.GetType().Name });
            throw;
        }

        lease?.Complete(!result.Succeeded && result.IsCertainFailure);
        if (!result.Succeeded)
        {
            _options.Log.Warning($"RPC DLL 주입 실패 ({RpcReasonTexts.ProcessList([attempt.Process])}, 단계 {result.Step}, 오류 {result.ErrorCode})");
        }

        _journal.Ended(attempt with { EndedAt = _options.Clock.GetUtcNow(), Result = result });
    }

    private void WarnIfUninjectable(RpcProcess process, ProcessClass? classification, long? creationTime)
    {
        if (classification is { } kind)
        {
            _options.Uninjectable?.Observe(new ClassifiedProcess(kind, process) { CreationTime = creationTime });
        }
    }

    private sealed record ProcessIdentity(int ProcessId, long CreationTime);
}
