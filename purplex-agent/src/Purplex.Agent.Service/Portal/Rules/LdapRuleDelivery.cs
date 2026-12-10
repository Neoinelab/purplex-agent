using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>LDAP 배포의 내보내기: 후킹 설정 문서를 만들어 출처 "포털 배포"로 쓴다. DLL의 보고는 기다리지 않는다(BR-12).</summary>
public sealed class LdapRuleDelivery : IRuleDelivery
{
    private readonly HookDocumentFactory _factory;
    private readonly IHookDocumentSink _sink;

    public LdapRuleDelivery(HookDocumentFactory factory, IHookDocumentSink sink)
    {
        _factory = factory;
        _sink = sink;
    }

    // 쓰기 실패는 적용 추적기가 상태 사유로 남긴다.
    public void Deliver(RuleFileContent file, CancellationToken cancellationToken)
    {
        if (_factory.Create(file).Document is { } document)
        {
            _sink.Publish(document, ApplyOrigin.PortalDeploy);
        }
    }
}
