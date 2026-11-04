using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.StaticState.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class StaticStateRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.StaticState";

    [Fact]
    [Trait("Scenario", "HAR-001/S-17")]
    public void Check_WritableStaticsAndMutableCollections_ReportsEachMember()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = MutableStaticRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(
                Keys.Of(typeof(Holder), "::Changed"),
                Keys.Of(typeof(Holder), "::Level"),
                Keys.Of(typeof(Holder), "::Mode"),
                Keys.Of(typeof(Holder), "::_allowed"),
                Keys.Of(typeof(Holder), "::_count"),
                Keys.Of(typeof(Holder), "::_names"),
                Keys.Of(typeof(Holder), "::_slot")),
            Keys.From(violations));
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-18")]
    public void Check_ConstantsReadOnlyImmutableAndGetterOnly_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = MutableStaticRule.Check(scope);

        Assert.Empty(violations);
    }
}
