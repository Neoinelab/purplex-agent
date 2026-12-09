using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Startup;

/// <summary>두 경로와 그 경로가 함께 쓰는 서비스 묶음.</summary>
public sealed record InjectionRunners(NewInjectionPath NewPath, ReconnectPath Reconnect, PathServices Services)
{
    public LsassInjectionCoordinator? Coordinator { get; init; }
}

/// <summary>
/// 시작 경로의 5~9단계(BR-56): 준비, 대상 확인, 경로 실행. 주입하지 못한 원인이 여럿이면 시작 경로에서 가장 먼저 만난 하나만 사유로 쓴다(BR-54).
/// 순서는 함수 위치, 준비, 대상 확인이다. 재연결 경로는 DLL이 이미 있으므로 앞선 원인이 있어도 계속한다.
/// </summary>
public sealed class InjectionStartup
{
    private readonly InjectionPreparer _preparer;
    private readonly InjectionRoutes _routes;
    private readonly InjectionRunners _runners;

    public InjectionStartup(InjectionPreparer preparer, InjectionRoutes routes, InjectionRunners runners)
    {
        _preparer = preparer;
        _routes = routes;
        _runners = runners;
    }

    public Task RunAsync(HookDocument? firstDocument, CancellationToken cancellationToken) =>
        RunAsync(firstDocument, offsetsUnavailable: false, cancellationToken);

    /// <summary>시작 때 고른 규칙으로 진행한다. 함수 위치 실패는 문서가 없는 다른 이유보다 먼저 만난 원인으로 쓴다.</summary>
    public Task RunAsync(StartupRuleSelection selection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return RunAsync(selection.Document, selection.OffsetsUnavailable, cancellationToken);
    }

    private async Task RunAsync(HookDocument? firstDocument, bool offsetsUnavailable, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var preparation = await _preparer.PrepareAsync(firstDocument, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var route = _routes.Choose();
        cancellationToken.ThrowIfCancellationRequested();
        if (route.Kind == RouteKind.Reconnect)
        {
            _runners.Services.Journal?.Target(route.Request!.ProcessId);
            await _runners.Reconnect.RunAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var earlierCause = EarlierCause(offsetsUnavailable, preparation);
        if (earlierCause is not null || route.Kind == RouteKind.Blocked)
        {
            _runners.Coordinator?.Skip("ldap");
            var cause = earlierCause ?? route.Cause!;
            _runners.Services.SetInjectionReason(cause);
            _runners.Services.Journal?.Skip(cause);
            return;
        }

        await _runners.NewPath.RunAsync(route.Request!, cancellationToken).ConfigureAwait(false);
    }

    private static string? EarlierCause(bool offsetsUnavailable, PreparationResult preparation)
    {
        if (offsetsUnavailable)
        {
            return InjectionReasons.OffsetsFailure;
        }

        return preparation.Succeeded ? null : InjectionReasons.PreparationFailed(preparation.FailedStages);
    }
}
