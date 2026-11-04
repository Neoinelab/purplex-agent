using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.CollaboratorBundles.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class CollaboratorBundleRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.CollaboratorBundles";

    // Scenario: HAR-001/S-29 협력자 속성 4개 이상인 비 record 클래스를 받는 생성자를 잡는다
    [Fact]
    [Trait("Scenario", "HAR-001/S-29")]
    public void Check_ConstructorTakingFourCollaboratorBundle_ReportsConsumerAndBundle()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = CollaboratorBundleRule.Check(scope);

        Assert.Equal(
            [new Violation($"{typeof(Stage).FullName} <- {typeof(Everything).FullName}", "협력자 속성 4개")],
            violations);
    }

    // Scenario: HAR-001/S-30 역할별 record와 작은 묶음은 허용된다
    [Fact]
    [Trait("Scenario", "HAR-001/S-30")]
    public void Check_RoleRecordSmallBundleOptionsAndLists_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = CollaboratorBundleRule.Check(scope);

        Assert.Empty(violations);
    }
}
