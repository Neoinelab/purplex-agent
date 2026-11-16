using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>현재 정보를 다시 확인한 뒤 프로세스 수명마다 한 번만 시도한다.</summary>
internal sealed class RpcCandidateExecution
{
    private readonly RpcInjectionOptions _options;
    private readonly HashSet<ProcessIdentity> _attempted = [];
    private int _attemptedCount;
    private bool _criticalParticipated;

    public RpcCandidateExecution(RpcInjectionOptions options) => _options = options;

    public int AttemptedCount => Volatile.Read(ref _attemptedCount);

    public void FinishInitialDiscovery()
    {
        if (!_criticalParticipated)
        {
            _options.CriticalCoordinator?.Skip("rpc");
        }
    }

    public async Task RunAsync(ProcessEntry entry, CancellationToken cancellationToken)
    {
        if (!_options.Readiness.IsReady || !_options.Target.IncludesProcess(entry.ProcessId))
        {
            return;
        }

        var detail = _options.Processes.ReadDetail(entry.ProcessId, cancellationToken);
        if (!detail.Exists || detail.ImagePath is null || _options.Target.IsSelfImage(detail.ImagePath))
        {
            return;
        }

        var critical = string.Equals(detail.ImagePath, _options.CriticalImagePath, StringComparison.OrdinalIgnoreCase);
        if (critical && detail.CreationTime is { } criticalCreationTime)
        {
            _options.CriticalCoordinator?.BindCriticalProcess(entry.ProcessId, criticalCreationTime);
        }

        var classification = ProcessClassifier.Classify(detail, _options.Target.OurDllName);
        var identity = detail.CreationTime is { } knownTime ? new ProcessIdentity(entry.ProcessId, knownTime) : null;
        if (identity is not null && _attempted.Contains(identity))
        {
            return;
        }

        if (classification == ProcessClass.Injected && critical)
        {
            _criticalParticipated = true;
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

        using var lease = critical && _options.CriticalCoordinator is { } coordinator
            ? await coordinator.EnterAsync("rpc", cancellationToken).ConfigureAwait(false)
            : null;
        if (lease?.BlockedReason is { } blocked)
        {
            _options.Log.Warning($"RPC 중요 프로세스 주입을 건너뜁니다: {blocked}");
            return;
        }

        if (critical)
        {
            _criticalParticipated = true;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!_options.Readiness.IsReady)
        {
            return;
        }

        _attempted.Add(new ProcessIdentity(entry.ProcessId, creationTime));
        Volatile.Write(ref _attemptedCount, _attempted.Count);
        var result = _options.Attempt.Run(new InjectionRequest(entry.ProcessId, _options.DllPath) { CreationTime = creationTime });
        lease?.Complete(!result.Succeeded && result.IsCertainFailure);
        if (!result.Succeeded)
        {
            var process = new RpcProcess(entry.ImageName, entry.ProcessId);
            _options.Log.Warning($"RPC DLL 주입 실패 ({RpcReasonTexts.ProcessList([process])}, 단계 {result.Step}, 오류 {result.ErrorCode})");
        }
    }

    private sealed record ProcessIdentity(int ProcessId, long CreationTime);
}
