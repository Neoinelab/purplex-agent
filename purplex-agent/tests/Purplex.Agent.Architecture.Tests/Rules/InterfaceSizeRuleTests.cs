using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.InterfaceSize;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class InterfaceSizeRuleTests
{
    [Fact]
    [Trait("Scenario", "HAR-001/S-22")]
    public void Check_DeclaredMembersOverSeven_ReportsOnlyThatInterfaceWithCount()
    {
        var scope = SampleScopes.Namespace("Purplex.Agent.Architecture.Tests.Samples.InterfaceSize");

        var violations = InterfaceSizeRule.Check(scope);

        Assert.Equal([new Violation(Keys.Of<IEight>(""), "멤버 8개")], violations);
    }
}
