using System.Text;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Rules;

/// <summary>지금 운영에서 받지 않는 규칙(allow, 조건 없는 block)의 거부(PRD FR-RULE-07·08). 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class BannedRuleValidationTests
{
    [Theory]
    [InlineData("""{"action":"allow","match":{"opnum":3}}""")]
    [InlineData("""{"match":{"opnum":3}}""")]
    [InlineData("""{"action":"block"}""")]
    public void Validate_BannedRule_IsRejected(string rule)
    {
        using var validator = new NativeRuleDocumentValidator(AppContext.BaseDirectory);

        var result = validator.Validate(Document(rule), RuleKind.RpcRuleSet);

        Assert.False(result.Accepted);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Validate_BlockRuleWithCondition_IsAccepted()
    {
        using var validator = new NativeRuleDocumentValidator(AppContext.BaseDirectory);

        var result = validator.Validate(Document("""{"action":"block","match":{"opnum":3}}"""), RuleKind.RpcRuleSet);

        Assert.True(result.Accepted);
    }

    private static byte[] Document(string rule) =>
        Encoding.UTF8.GetBytes($$"""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[{{rule}}]}""");
}
