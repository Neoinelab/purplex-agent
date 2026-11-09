using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>시작 경로의 5~9단계: 준비, 대상 확인, 경로 실행. 고른 규칙을 준비 중간 단계에 건네고 Core의 순서에 맡긴다.</summary>
public sealed class InjectionStep
{
    private readonly InjectionStartup _startup;
    private readonly StartupHandoff _handoff;

    public InjectionStep(InjectionStartup startup, StartupHandoff handoff)
    {
        _startup = startup;
        _handoff = handoff;
    }

    public Task RunAsync(StartupRuleSelection selection, CancellationToken cancellationToken)
    {
        _handoff.Selection = selection;
        return _startup.RunAsync(selection, cancellationToken);
    }
}
