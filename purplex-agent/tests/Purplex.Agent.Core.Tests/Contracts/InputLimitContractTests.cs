using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>계약(LDAP-008): 네이티브 purplex-rules-tests와 같은 입력 상한 예시를 C# 래퍼와 P/Invoke로 확인한다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class InputLimitContractTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory);

    // Scenario: LDAP-008/S-09 통과하는 상한 예시의 정규화 바이트와 해시
    [Theory]
    [Trait("Scenario", "LDAP-008/S-09")]
    [InlineData("ldap-install-default.json", "ldap-empty.canonical.json", "ldap-empty.hash")]
    [InlineData("extra/ldap-input-limits.json", "extra/ldap-input-limits.canonical.json", "extra/ldap-input-limits.hash")]
    [InlineData("appendix-b/b1-1.json", "appendix-b/b1-1.canonical.json", "appendix-b/b1-1.hash")]
    public void Normalize_InputLimitSample_HasRecordedBytesAndHash(string input, string canonical, string hash)
    {
        // Given
        var document = RuleFixtures.Bytes(input);
        // When
        var result = _validator.Normalize(document, RuleKind.LdapRuleSet, RuleFixtures.StandardContext());
        // Then
        Assert.True(result.Accepted, string.Join("; ", result.Errors));
        Assert.Empty(result.Errors);
        Assert.Equal(RuleFixtures.Text(canonical), RuleFixtures.CanonicalText(result));
        Assert.Equal(RuleFixtures.Text(hash), RuleFixtures.HashText(result.Hash));
    }

    // Scenario: LDAP-008/S-10 거부되는 상한 예시의 오류 목록
    [Theory]
    [Trait("Scenario", "LDAP-008/S-10")]
    [InlineData("ldap-input-limits-rejected")]
    [InlineData("rpc-input-limits")]
    [InlineData("platform-input-limits")]
    public void Validate_RejectedInputLimitSample_HasRecordedErrorsAndNoBytes(string id)
    {
        // Given
        var document = RuleFixtures.Bytes($"extra/{id}.json");
        var expected = RuleFixtures.Lines($"extra/{id}.errors.txt");
        // When
        var validated = _validator.Validate(document, RuleKind.Any);
        var normalized = _validator.Normalize(document, RuleKind.Any, RuleFixtures.StandardContext());
        // Then
        Assert.False(validated.Accepted);
        Assert.Equal(expected, validated.Errors);
        Assert.False(normalized.Accepted);
        Assert.Equal(expected, normalized.Errors);
        Assert.True(normalized.CanonicalBytes.IsEmpty);
        Assert.Equal(0UL, normalized.Hash);
    }

    // Scenario: LDAP-008/S-11 상한이 든 정규화 문서로 만든 후킹 설정 문서가 양쪽에서 같다
    [Fact]
    [Trait("Scenario", "LDAP-008/S-11")]
    public void Build_RuleSetWithInputLimits_ProducesTheSampleDocumentAndHash()
    {
        // Given
        var ruleSet = RuleFixtures.Bytes("extra/ldap-input-limits.canonical.json");
        var values = ContractSamples.ReadText("hook-config/offsets.tsv").Split('\n')
            .Select(line => line.Split('\t'))
            .ToDictionary(cells => cells[0], cells => uint.Parse(cells[1], CultureInfo.InvariantCulture));
        var offsets = new HookOffsets(HookOffsets.KeyNames.Select(name => values[name]).ToList());
        using var builder = new NativeHookConfigBuilder(AppContext.BaseDirectory);
        // When
        var result = builder.Build(ruleSet, offsets, ContractSamples.ReadText("hook-config/log-path.txt"));
        // Then
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(ContractSamples.ReadText("hook-config/ldap-input-limits.hook-config.json"), Encoding.UTF8.GetString(result.Document.Span));
        Assert.Equal(ContractSamples.ReadText("hook-config/ldap-input-limits.hook-config.hash"), result.Hash.ToString("x16", CultureInfo.InvariantCulture));
    }

    public void Dispose() => _validator.Dispose();
}
