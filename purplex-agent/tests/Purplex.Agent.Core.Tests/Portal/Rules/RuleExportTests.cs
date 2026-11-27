using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>시작 때 미리 받는 REST 요청의 주소와 시도 결과 나누기(PORTAL-002 BR-37~BR-39).</summary>
public sealed class RuleExportTests
{
    // Scenario: PORTAL-002/S-43 선적재 요청 주소를 만든다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-43")]
    [InlineData("https://mgmt-server:443", "DC01", RuleDeployKind.Ldap, "https://mgmt-server:443/api/rule/config/export?agent_id=DC01&kind=LdapRuleSet")]
    [InlineData("http://10.0.0.9:18080/", "DC 01", RuleDeployKind.Rpc, "http://10.0.0.9:18080/api/rule/config/export?agent_id=DC%2001&kind=RpcRuleSet")]
    [InlineData("https://portal.example/purplex", "dc&01", RuleDeployKind.Ldap, "https://portal.example/purplex/api/rule/config/export?agent_id=dc%2601&kind=LdapRuleSet")]
    public void Build_PortalUrlAndAgentId_EscapesAgentIdAndAppendsKind(string portal, string agentId, RuleDeployKind kind, string expected)
    {
        Assert.Equal(expected, RuleExportAddress.Build(portal, agentId, kind));
    }

    public static TheoryData<string, RuleExportNext, string> Verdicts => new()
    {
        { "HTTP 500", RuleExportNext.Retry, "HTTP 500" },
        { "HTTP 401", RuleExportNext.Retry, "HTTP 401" },
        { "10,000ms 초과", RuleExportNext.Retry, "시간 초과 (10000ms)" },
        { "HttpRequestException", RuleExportNext.Retry, "HttpRequestException: 연결 거부" },
        { "text/html", RuleExportNext.UseDisk, "응답이 JSON이 아님 (Content-Type text/html)" },
        { "Content-Type 없음", RuleExportNext.UseDisk, "응답이 JSON이 아님 (Content-Type 없음)" },
        { "application/JSON", RuleExportNext.Succeeded, "" },
    };

    private static RuleExportAttempt AttemptOf(string name) => name switch
    {
        "HTTP 500" => RuleExportAttempt.Http(500, "application/json", bodyLength: 0),
        "HTTP 401" => RuleExportAttempt.Http(401, null, bodyLength: 0),
        "10,000ms 초과" => RuleExportAttempt.TimedOut(),
        "HttpRequestException" => RuleExportAttempt.Failed(new HttpRequestException("연결 거부")),
        "text/html" => RuleExportAttempt.Http(200, "text/html", bodyLength: 20),
        "Content-Type 없음" => RuleExportAttempt.Http(200, null, bodyLength: 20),
        _ => RuleExportAttempt.Http(200, "application/JSON", bodyLength: 20),
    };

    // Scenario: PORTAL-002/S-46 시도 결과를 다시 시도할 실패와 그렇지 않은 경우로 나눈다
    [Theory]
    [MemberData(nameof(Verdicts))]
    [Trait("Scenario", "PORTAL-002/S-46")]
    public void Classify_AttemptResult_ChoosesNextStepAndCause(string name, RuleExportNext next, string cause)
    {
        var verdict = RuleExportClassifier.Classify(AttemptOf(name));

        Assert.Equal(next, verdict.Next);
        Assert.Equal(cause, verdict.Cause);
    }
}
