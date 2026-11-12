using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// 시작 때 규칙을 고르며 생긴 거부 오류를 오류 하나당 경고 한 줄로 남긴다(BR-23, FR-LOG-06).
/// 두 보호의 로그가 한 파일에 섞이므로 RPC는 줄 앞머리(<c>RPC </c>)만 달리해 같은 코드를 쓴다.
/// </summary>
public sealed class StartupRejectionReporter
{
    private readonly IAgentLog _log;
    private readonly string _prefix;

    public StartupRejectionReporter(IAgentLog log, string prefix = "")
    {
        _log = log;
        _prefix = prefix;
    }

    public void Report(StartupRuleSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        Report(selection.Rejections, selection.EmptyDocumentError);
    }

    public void Report(RpcStartupSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        Report(selection.Rejections, selection.EmptyDocumentError);
    }

    private void Report(IReadOnlyList<string> rejections, string? emptyDocumentError)
    {
        foreach (var rejection in rejections)
        {
            _log.Warning(_prefix + rejection);
        }

        if (emptyDocumentError is { } error)
        {
            _log.Error($"{_prefix}빈 규칙 문서를 만들지 못했습니다: {error}");
        }
    }
}
