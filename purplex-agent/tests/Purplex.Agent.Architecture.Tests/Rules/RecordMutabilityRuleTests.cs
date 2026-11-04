using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.RecordMutability.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class RecordMutabilityRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.RecordMutability";

    [Fact]
    [Trait("Scenario", "HAR-001/S-20")]
    public void Check_RecordSettersAndFields_ReportsEachMutableMember()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = RecordMutabilityRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(
                Keys.Of<Hidden>("::B"),
                Keys.Of<Loose>("::A"),
                Keys.Of<Open>("::C"),
                Keys.Of<Point>("::X"),
                Keys.Of<Point>("::Y")),
            Keys.From(violations));
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-21")]
    public void Check_ImmutableRecordsAndPlainClass_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = RecordMutabilityRule.Check(scope);

        Assert.Empty(violations);
    }
}
