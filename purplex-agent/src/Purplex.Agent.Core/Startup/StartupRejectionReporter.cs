using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Startup;

/// <summary>시작 때 규칙을 고르며 생긴 거부 오류를 오류 하나당 경고 한 줄로 남긴다(BR-23, FR-LOG-06).</summary>
public sealed class StartupRejectionReporter
{
    private readonly IAgentLog _log;

    public StartupRejectionReporter(IAgentLog log)
    {
        _log = log;
    }

    public void Report(StartupRuleSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        foreach (var rejection in selection.Rejections)
        {
            _log.Warning(rejection);
        }

        if (selection.EmptyDocumentError is { } error)
        {
            _log.Error($"빈 규칙 문서를 만들지 못했습니다: {error}");
        }
    }
}
