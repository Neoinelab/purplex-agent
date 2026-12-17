using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>LDAP 배포의 내보내기: 후킹 설정 문서를 만들어 출처 "포털 배포"로 쓴다. DLL의 보고는 기다리지 않는다(BR-12).</summary>
public sealed class LdapRuleDelivery : IRuleDelivery
{
    private readonly IHookDocumentSink _sink;

    public LdapRuleDelivery(IHookDocumentSink sink)
    {
        _sink = sink;
    }

    // 쓰기 실패는 적용 추적기가 상태 사유로 남긴다.
    public void Deliver(RuleFileContent file, RuleCheckResult check, CancellationToken cancellationToken)
    {
        // 검증과 전달 사이의 재조회 실패가 파일 저장 뒤에 새로 발생하지 않게 같은 문서를 쓴다.
        var document = check.PreparedLdap ?? throw new InvalidOperationException("검증한 LDAP 문서가 없습니다");
        _sink.Publish(document, ApplyOrigin.PortalDeploy);
    }
}
