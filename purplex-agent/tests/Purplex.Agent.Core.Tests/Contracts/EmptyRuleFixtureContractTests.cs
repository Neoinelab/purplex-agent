using System.Text;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/ fixture를 C# 래퍼로 검증한다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class EmptyRuleFixtureContractTests
{
    // Scenario: AGT-001/S-02 빈 규칙 문서 fixture는 네이티브와 C#에서 똑같이 통과한다
    [Theory]
    [Trait("Scenario", "AGT-001/S-02")]
    [InlineData("rules/ldap-empty.json", "LdapRuleSet")]
    [InlineData("rules/rpc-empty.json", "RpcRuleSet")]
    public void Validate_EmptyRuleFixture_IsAcceptedWithoutErrors(string fixture, string expectedKind)
    {
        var text = ContractSamples.ReadText(fixture);
        var bytes = new UTF8Encoding(false).GetBytes(text);
        using var validator = new NativeRuleDocumentValidator(AppContext.BaseDirectory);

        var result = validator.Validate(bytes, RuleKind.Any);

        Assert.Contains($"\"kind\": \"{expectedKind}\"", text, StringComparison.Ordinal);
        Assert.True(result.Accepted);
        Assert.Empty(result.Errors);
    }
}
