using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>배포·조회 응답이 contracts/portal-ws/ 예시 파일과 바이트까지 같다(PORTAL-002 BR-30·BR-31·BR-50).</summary>
public sealed class RuleResponseFixtureTests
{
    private const string KindError = "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)";
    private static readonly PortalIdentity Identity = new("DC01", "10.0.70.5", "2026-11-19T01:02:03Z");

    private static void AssertSameBytes(string fixtureName, string messageType, RuleResponse response) =>
        Assert.Equal(
            PortalSamples.Utf8(PortalSamples.Fixture(fixtureName)),
            PortalSamples.Utf8(PortalMessages.Response(Identity, messageType, response.Payload)));

    private static RulePullInput PullInput(string document, RuleSummary summary, bool ruleUpdated) =>
        new(PortalSamples.Utf8(document), summary.UpdatedAt ?? new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.Zero), summary, ruleUpdated);

    public static TheoryData<string, string, string> Cases => new()
    {
        { "ldap-config-push-ok.agent.json", "ldap_config_push", "ldap-ok" },
        { "rpc-config-push-ok.agent.json", "rpc_config_push", "rpc-ok" },
        { "ldap-config-push-kind.agent.json", "ldap_config_push", "kind" },
        { "ldap-config-push-invalid.agent.json", "ldap_config_push", "invalid" },
        { "rpc-config-push-off.agent.json", "rpc_config_push", "off" },
        { "ldap-config-pull.agent.json", "ldap_config_pull", "pull" },
        { "rpc-config-pull-noversion.agent.json", "rpc_config_pull", "pull-noversion" },
    };

    // Scenario: PORTAL-002/S-03 배포·조회 응답의 글자가 계약 예시와 바이트까지 같다
    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Scenario", "PORTAL-002/S-03")]
    public void Response_ExampleValues_EqualsFixtureBytes(string fixtureName, string messageType, string input)
    {
        var response = input switch
        {
            "ldap-ok" => RuleResponses.Applied(RuleDeployKind.Ldap),
            "rpc-ok" => RuleResponses.Applied(RuleDeployKind.Rpc),
            "kind" => RuleResponses.ValidationFailed([KindError]),
            "invalid" => RuleResponses.ValidationFailed(
                ["rules[1].match.atributes: 알 수 없는 키입니다", "rules[3]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다"]),
            "off" => RuleResponses.ProtectionOff(RuleDeployKind.Rpc, ProtectionMode.Ldap),
            "pull" => RuleResponses.Pulled(PullInput(
                PortalSamples.Fixture("rule-export-ldap.portal.json"),
                new RuleSummary(RuleKind.LdapRuleSet, "2026.11.02-1", 1) { UpdatedAt = new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero) },
                ruleUpdated: true)),
            _ => RuleResponses.Pulled(PullInput(
                """{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}""",
                new RuleSummary(RuleKind.RpcRuleSet, null, 0),
                ruleUpdated: false)),
        };

        AssertSameBytes(fixtureName, messageType, response);
    }

    // Scenario: PORTAL-002/S-03 배포·조회 응답의 글자가 계약 예시와 바이트까지 같다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-03")]
    public void Response_KindFixtureMessage_ValidationErrorsAreTheOneKindError()
    {
        var response = RuleResponses.ValidationFailed([KindError]);

        Assert.Equal("문서 종류가 맞지 않습니다: " + KindError, response.Message);
        Assert.Equal([KindError], response.ValidationErrors);
    }

    // Scenario: PORTAL-002/S-03 배포·조회 응답의 글자가 계약 예시와 바이트까지 같다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-03")]
    public void Fixture_PushRequests_CarryDocumentStringReadableByReader()
    {
        var message = PortalReader.Read(PortalSamples.Utf8(PortalSamples.Fixture("ldap-config-push-kind.portal.json")), isText: true).Message!;

        var read = RuleDeployReader.Read(message);

        Assert.Equal(PortalSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}"""), read.Document);
    }
}
