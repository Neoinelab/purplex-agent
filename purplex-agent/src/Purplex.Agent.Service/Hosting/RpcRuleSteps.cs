using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Service.Portal.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// RPC 시작 경로의 1~3단계: 규칙 파일 감시를 시작하고(실패해도 경고만), 규칙을 고르고, 거부 오류를 로그에 남긴다(RPC-004 BR-10, BR-12).
/// 감시가 먼저여야 고른 뒤의 변경을 놓치지 않는다. 단계 사이마다 멈춤 요청을 확인한다(BR-23).
/// </summary>
public sealed class RpcRuleChoice
{
    private readonly RuleWatchStart _watcher;
    private readonly RpcStartupSelector _selector;
    private readonly StartupRejectionReporter _reporter;

    public RpcRuleChoice(RuleWatchStart watcher, RpcStartupSelector selector, StartupRejectionReporter reporter)
    {
        _watcher = watcher;
        _selector = selector;
        _reporter = reporter;
    }

    public RpcStartupSelection Begin(CancellationToken cancellationToken)
    {
        _watcher.Start();
        cancellationToken.ThrowIfCancellationRequested();
        var selection = _selector.Select();
        _reporter.Report(selection);
        return selection;
    }
}

/// <summary>첫 쓰기의 재시도 간격과 현재 문서 유무를 읽는 협력자다.</summary>
public sealed record RpcStartupRetry(RpcApplyTracker Tracker, TimeProvider Clock);

/// <summary>고른 첫 문서를 쓰고 실패한 경우만 재시도한다. 파일을 다시 읽지는 않는다.</summary>
public sealed class RpcFirstWrite
{
    private readonly object _gate = new();
    private readonly RpcRuleApplier _applier;
    private readonly RuleFileBaseline _baseline;
    private readonly RpcStartupRetry? _retry;
    private RpcStartupSelection? _pending;
    private DateTimeOffset _nextTry;
    private CancellationToken _startupStop;

    public RpcFirstWrite(RpcRuleApplier applier, RuleFileBaseline baseline, RpcStartupRetry? retry = null)
    {
        _applier = applier;
        _baseline = baseline;
        _retry = retry;
    }

    public void Run(RpcStartupSelection selection, CancellationToken cancellationToken)
    {
        // 멈춘 뒤에 풀린 경로가 공유 메모리를 처음 만들지 않게 쓰기 직전에 확인한다(BR-23).
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _startupStop = cancellationToken;
            Write(selection, cancellationToken);
        }
    }

    public void RetryIfNeeded()
    {
        lock (_gate)
        {
            if (_retry is null || _pending is null || _startupStop.IsCancellationRequested)
            {
                return;
            }

            if (_retry.Tracker.Current is not null)
            {
                _pending = null;
                return;
            }

            if (_retry.Clock.GetUtcNow() >= _nextTry)
            {
                Write(_pending, _startupStop);
            }
        }
    }

    private void Write(RpcStartupSelection selection, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var outcome = _applier.ApplyStartup(selection);
        cancellationToken.ThrowIfCancellationRequested();
        _baseline.RecordStartup(selection.Source, selection.FileBytes, outcome.Applied);
        _pending = outcome.Applied || selection.Document is null ? null : selection;
        _nextTry = (_retry?.Clock.GetUtcNow() ?? DateTimeOffset.MinValue) + TimeSpan.FromSeconds(10);
    }
}

/// <summary>RPC 시작 경로의 1~5단계 전체.</summary>
public sealed class RpcRuleStep
{
    private readonly RpcRuleChoice _choice;
    private readonly RpcFirstWrite _write;
    private readonly RuleTurns _turns;

    public RpcRuleStep(RpcRuleChoice choice, RpcFirstWrite write, RuleTurns turns)
    {
        _choice = choice;
        _write = write;
        _turns = turns;
    }

    /// <summary>첫 문서 쓰기가 끝나면 시작 때 적용이 끝난 것이다. 예상하지 못한 예외로 끝나면 포털 배포를 거절하게 알린다(PORTAL-002 BR-20).</summary>
    public void Run(CancellationToken cancellationToken)
    {
        try
        {
            _write.Run(_choice.Begin(cancellationToken), cancellationToken);
            _turns.Rpc.StartupDone();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _turns.Rpc.StartupFailed(RuleStartFailure.PathError);
            throw;
        }
    }
}
