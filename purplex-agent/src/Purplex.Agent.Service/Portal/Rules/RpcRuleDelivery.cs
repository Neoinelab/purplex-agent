using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>
/// RPC 배포의 내보내기: 공유 메모리에 쓰고 Windows 내장 필터를 한 번 다시 처리한 뒤 바로 답한다(PORTAL-002 BR-10·BR-16~BR-19).
/// RPC DLL의 적용 보고는 기다리지 않는다. 쓰기가 실패하면 저장한 파일을 되돌리고 내장 필터는 처리하지 않는다.
/// </summary>
public sealed class RpcRuleDelivery : IRuleDelivery
{
    private readonly RpcRuleApplier _applier;
    private readonly IPlatformFilterReprocessor _filters;
    private readonly RuleDocumentSaver _saver;

    public RpcRuleDelivery(RpcRuleApplier applier, IPlatformFilterReprocessor filters, RuleDocumentSaver saver)
    {
        _applier = applier;
        _filters = filters;
        _saver = saver;
    }

    public Task<RuleResponse?> DeliverAsync(RuleFileContent file, CancellationToken cancellationToken) => Task.FromResult(Deliver(file, cancellationToken));

    private RuleResponse? Deliver(RuleFileContent file, CancellationToken stop)
    {
        var applied = _applier.Apply(file, ApplyOrigin.PortalDeploy);
        if (!applied.Applied)
        {
            return applied.Logged
                ? RuleResponses.SharedMemoryFailed(applied.Errors[0], _saver.Restore())
                : RuleResponses.ValidationFailed(applied.Errors);
        }

        // 서비스가 멈추기 시작했으면 공유 메모리까지만 마치고 내장 필터는 다음 시작의 처리에 맡긴다(BR-29).
        if (stop.IsCancellationRequested)
        {
            return null;
        }

        var result = _filters.Reprocess();
        return result.Kind is PlatformFilterReprocessKind.AllCreated or PlatformFilterReprocessKind.PartiallyCreated
            or PlatformFilterReprocessKind.ClearedFileMissing or PlatformFilterReprocessKind.ClearedNoRules
            ? RuleResponses.Applied(RuleDeployKind.Rpc)
            : RuleResponses.FilterNotApplied(result.Reason ?? string.Empty);
    }
}
