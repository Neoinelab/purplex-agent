using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.Callbacks.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class CallbackRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.Callbacks";

    // Scenario: HAR-001/S-23 바꿀 수 있는 대리자 속성·필드를 잡는다
    [Fact]
    [Trait("Scenario", "HAR-001/S-23")]
    public void Check_ReplaceableDelegateMembers_ReportsEachMember()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = CallbackMutabilityRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(
                Keys.Of<Hooks>("::Handler"),
                Keys.Of<Hooks>("::Next"),
                Keys.Of<Hooks>("::OnChanged"),
                Keys.Of<Hooks>("::Raw")),
            Keys.From(violations));
    }

    // Scenario: HAR-001/S-24 event·init 전용·private set·readonly 필드는 허용된다
    [Fact]
    [Trait("Scenario", "HAR-001/S-24")]
    public void Check_EventsInitPrivateSetAndReadOnlyFields_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = CallbackMutabilityRule.Check(scope);

        Assert.Empty(violations);
    }
}
