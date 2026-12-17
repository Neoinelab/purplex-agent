using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>
/// RPC 배포의 내보내기: 공유 메모리에 쓰고 Windows 내장 필터를 한 번 다시 처리한다(PORTAL-002 BR-10·BR-16~BR-19).
/// 결과는 응답에 넣지 않는다. 실패는 적용 부품과 필터 처리가 로그와 상태 사유로 남긴다.
/// </summary>
public sealed class RpcRuleDelivery : IRuleDelivery
{
    private readonly RpcRuleApplier _applier;
    private readonly IPlatformFilterReprocessor _filters;

    public RpcRuleDelivery(RpcRuleApplier applier, IPlatformFilterReprocessor filters)
    {
        _applier = applier;
        _filters = filters;
    }

    public void Deliver(RuleFileContent file, RuleCheckResult check, CancellationToken cancellationToken)
    {
        // 서비스가 멈추기 시작했으면 공유 메모리까지만 마치고 내장 필터는 다음 시작의 처리에 맡긴다(BR-29).
        if (_applier.Apply(file, ApplyOrigin.PortalDeploy).Applied && !cancellationToken.IsCancellationRequested)
        {
            _filters.Reprocess();
        }
    }
}
