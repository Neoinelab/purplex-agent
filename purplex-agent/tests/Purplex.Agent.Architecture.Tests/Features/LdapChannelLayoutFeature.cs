using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Products;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Features;

/// <summary>Feature: LDAP 통로를 담는 새 Communication 프로젝트가 의존 방향과 P/Invoke 위치 규칙을 지킨다. 대체: 없음(빌드된 실제 어셈블리)</summary>
public sealed class LdapChannelLayoutFeature
{
    private const string Communication = "Purplex.Agent.Communication";

    // Scenario: LDAP-001/S-76 새 프로젝트가 의존 방향을 지킨다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-76")]
    public void Communication_ReferencesOnlyCoreAmongAgentAssemblies()
    {
        // Given
        var products = GivenProductAssembliesBesideThisTestRun();
        // When
        var references = WhenReferencesOfProjectAreRead(products, Communication);
        // Then
        Assert.Equal(["Purplex.Agent.Core"], references.Where(name => name.StartsWith("Purplex.Agent.", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    // Scenario: LDAP-001/S-76 새 프로젝트가 의존 방향을 지킨다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-76")]
    public void Core_DoesNotReferenceCommunicationOrInfrastructure()
    {
        // Given
        var products = GivenProductAssembliesBesideThisTestRun();
        // When
        var references = WhenReferencesOfProjectAreRead(products, "Purplex.Agent.Core");
        // Then
        Assert.DoesNotContain(references, name => name is Communication or "Purplex.Agent.Infrastructure");
    }

    // Scenario: LDAP-001/S-76 새 프로젝트가 의존 방향을 지킨다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-76")]
    public void DependencyDirectionRule_OnRealProducts_FlagsNothingAboutCommunication()
    {
        // Given
        var products = GivenProductAssembliesBesideThisTestRun();
        // When
        var violations = Keys.From(DependencyDirectionRule.Check(products.References()));
        // Then
        Assert.DoesNotContain(violations, key => key.Contains(Communication, StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-76 새 프로젝트가 의존 방향을 지킨다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-76")]
    public void NativeDeclarationRule_OnRealProducts_FlagsNoPInvokeOutsideNativeMethodsTypes()
    {
        // Given
        var products = GivenProductAssembliesBesideThisTestRun();
        // When
        var violations = Keys.From(NativeDeclarationRule.Check(products.Scope));
        // Then
        Assert.DoesNotContain(violations, key => key.Contains(Communication, StringComparison.Ordinal));
    }

    private static ProductInspection GivenProductAssembliesBesideThisTestRun() =>
        ProductInspection.Open(AppContext.BaseDirectory);

    private static IReadOnlyList<string> WhenReferencesOfProjectAreRead(ProductInspection products, string folder) =>
        Assert.Single(products.References(), r => r.Project.Folder == folder).References;
}
