using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>규칙 배포·선적재 로그 문구(PORTAL-002 4.4절).</summary>
public sealed class RuleLogTextTests
{
    public static TheoryData<string, string> Texts => new()
    {
        { "D1", "포털 규칙 배포를 받았습니다: RPC (312바이트)" },
        { "D6", "포털에서 규칙을 미리 받지 못했습니다: LDAP: HTTP 503 (시도 2/3, 5초 뒤 다시 시도)" },
        { "D7", "포털에서 규칙을 미리 받지 못해 디스크 규칙으로 진행합니다: LDAP: 시간 초과 (10000ms)" },
        { "D12", "보호가 꺼져 있거나 시작하지 않아 포털에서 규칙을 미리 받지 않습니다: RPC" },
        { "D13", "포털 규칙 조회에 응답했습니다: rpc_config_pull (ruleUpdated true)" },
    };

    private static string TextOf(string id) => id switch
    {
        "D1" => PortalRuleLogText.Received(RuleDeployKind.Rpc, 312),
        "D6" => PortalRuleLogText.PreloadRetry(RuleDeployKind.Ldap, "HTTP 503", 2),
        "D7" => PortalRuleLogText.PreloadGaveUp(RuleDeployKind.Ldap, "시간 초과 (10000ms)"),
        "D12" => PortalRuleLogText.PreloadSkipped(RuleDeployKind.Rpc),
        _ => PortalRuleLogText.PullAnswered("rpc_config_pull", ruleUpdated: true),
    };

    // Scenario: PORTAL-002/S-56 로그 문구가 4.4절 글자와 같다
    [Theory]
    [MemberData(nameof(Texts))]
    [Trait("Scenario", "PORTAL-002/S-56")]
    public void Text_EachLogCase_EqualsSpecSentence(string id, string expected)
    {
        Assert.Equal(expected, TextOf(id));
    }
}
