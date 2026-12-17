using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>
/// 계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/extra/ldap-users-sid.* 예시를 C# 래퍼로 확인한다.
/// 실제 purplex-rules.dll을 쓴다. 이름→SID 표는 normalize-context.tsv의 CORP\alice·CORP\bob이다.
/// </summary>
public sealed class UserSidContractTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory);

    // Scenario: LDAP-009/S-01 사용자와 예외 사용자 정규화에는 SID만 남는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-01")]
    [Trait("Scenario", "LDAP-007/S-03")]
    public void Normalize_UsersAndExceptUsersByName_ReturnsRecordedBytesHashAndLookups()
    {
        var document = RuleFixtures.Bytes("extra/ldap-users-sid.json");

        var normalized = _validator.Normalize(document, RuleKind.LdapRuleSet, RuleFixtures.StandardContext());

        Assert.True(normalized.Accepted);
        Assert.Empty(normalized.Errors);
        Assert.Empty(normalized.Warnings);
        Assert.Equal(RuleFixtures.Text("extra/ldap-users-sid.canonical.json"), RuleFixtures.CanonicalText(normalized));
        Assert.Equal(RuleFixtures.Text("extra/ldap-users-sid.hash"), RuleFixtures.HashText(normalized.Hash));
        Assert.Equal(RuleFixtures.Lines("extra/ldap-users-sid.lookups.txt"), RuleFixtures.LookupLines(normalized.Lookups));
    }

    public void Dispose() => _validator.Dispose();
}
