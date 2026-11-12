using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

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

/// <summary>RPC 시작 경로의 4~5단계: 고른 문서를 RPC 공유 메모리에 쓰고 기준 바이트를 정한다(RPC-004 BR-13). 파일을 다시 읽지 않는다.</summary>
public sealed class RpcFirstWrite
{
    private readonly RpcRuleApplier _applier;
    private readonly RuleFileBaseline _baseline;

    public RpcFirstWrite(RpcRuleApplier applier, RuleFileBaseline baseline)
    {
        _applier = applier;
        _baseline = baseline;
    }

    public void Run(RpcStartupSelection selection, CancellationToken cancellationToken)
    {
        // 멈춘 뒤에 풀린 경로가 공유 메모리를 처음 만들지 않게 쓰기 직전에 확인한다(BR-23).
        cancellationToken.ThrowIfCancellationRequested();
        var outcome = _applier.ApplyStartup(selection);
        cancellationToken.ThrowIfCancellationRequested();
        _baseline.RecordStartup(selection.Source, selection.FileBytes, outcome.Applied);
    }
}

/// <summary>RPC 시작 경로의 1~5단계 전체.</summary>
public sealed class RpcRuleStep
{
    private readonly RpcRuleChoice _choice;
    private readonly RpcFirstWrite _write;

    public RpcRuleStep(RpcRuleChoice choice, RpcFirstWrite write)
    {
        _choice = choice;
        _write = write;
    }

    public void Run(CancellationToken cancellationToken) => _write.Run(_choice.Begin(cancellationToken), cancellationToken);
}
