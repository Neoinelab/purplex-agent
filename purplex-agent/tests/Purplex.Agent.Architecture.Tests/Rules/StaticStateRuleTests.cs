using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.StaticState.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class StaticStateRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.StaticState";

    // Scenario: HAR-001/S-17 쓰기 가능한 정적 필드·속성과 가변 컬렉션을 잡는다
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

    // Scenario: HAR-001/S-18 불변 정적 멤버는 허용된다
    [Fact]
    [Trait("Scenario", "HAR-001/S-18")]
    public void Check_ConstantsReadOnlyImmutableAndGetterOnly_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = MutableStaticRule.Check(scope);

        Assert.Empty(violations);
    }
}
