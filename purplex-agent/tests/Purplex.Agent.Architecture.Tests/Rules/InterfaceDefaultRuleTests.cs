using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.InterfaceDefaults.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class InterfaceDefaultRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.InterfaceDefaults";

    // Scenario: HAR-001/S-25 default 구현과 정적 비추상 멤버를 잡는다
    [Fact]
    [Trait("Scenario", "HAR-001/S-25")]
    public void Check_DefaultBodiesAndStaticNonAbstract_ReportsMemberNames()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = InterfaceDefaultRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(Keys.Of<IDefaults>("::F"), Keys.Of<IDefaults>("::Make"), Keys.Of<IDefaults>("::Name")),
            Keys.From(violations));
    }

    // Scenario: HAR-001/S-26 추상 멤버·static abstract·const는 허용된다
    [Fact]
    [Trait("Scenario", "HAR-001/S-26")]
    public void Check_AbstractStaticAbstractAndConst_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = InterfaceDefaultRule.Check(scope);

        Assert.Empty(violations);
    }
}
