using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>시작 경로의 2~4단계: 규칙 파일 감시를 시작하고(실패해도 경고만), 규칙을 고르고, 거부 오류를 로그에 남긴다(BR-26, BR-23). 감시가 먼저여야 고른 뒤의 변경을 놓치지 않는다.</summary>
public sealed class StartupRuleStep
{
    private readonly RuleWatchStart _watcher;
    private readonly StartupRuleSelector _selector;
    private readonly StartupRejectionReporter _reporter;

    public StartupRuleStep(RuleWatchStart watcher, StartupRuleSelector selector, StartupRejectionReporter reporter)
    {
        _watcher = watcher;
        _selector = selector;
        _reporter = reporter;
    }

    public StartupRuleSelection Begin()
    {
        _watcher.Start();
        var selection = _selector.Select();
        _reporter.Report(selection);
        return selection;
    }
}
