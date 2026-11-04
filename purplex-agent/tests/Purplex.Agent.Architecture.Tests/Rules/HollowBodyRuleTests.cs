using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.HollowBodies.Breaking;
using Purplex.Agent.Architecture.Tests.Support;
using BlockBodies = Purplex.Agent.Architecture.Tests.Samples.HollowBodies.BlockBodies;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class HollowBodyRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.HollowBodies";

    [Fact]
    [Trait("Scenario", "HAR-001/S-27")]
    public void Check_EmptyCompletedTaskAndNotImplementedBodies_ReportsInterfaceMembers()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");
        var worker = typeof(IWorker).FullName;

        var violations = HollowBodyRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(
                Keys.Of<IdleWorker>($"::{worker}.Count"),
                Keys.Of<IdleWorker>($"::{worker}.FlushAsync"),
                Keys.Of<IdleWorker>($"::{worker}.Stop"),
                Keys.Of<QuietWorker>($"::{worker}.Stop")),
            Keys.From(violations));
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-28")]
    public void Check_FrameworkInterfaceRealBodyAndAbstractClass_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = HollowBodyRule.Check(scope);

        Assert.Empty(violations);
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-27")]
    public void Check_BlockBodiedHollowMembers_ReportsThemInDebugAndRelease()
    {
        var scope = SampleScopes.Namespace(Samples + ".BlockBodies");
        var flusher = typeof(BlockBodies.IFlusher).FullName;

        var violations = HollowBodyRule.Check(scope);

        Assert.Equal(
            Keys.Sorted(
                Keys.Of<BlockBodies.BlockFlusher>($"::{flusher}.Count"),
                Keys.Of<BlockBodies.BlockFlusher>($"::{flusher}.FlushAsync")),
            Keys.From(violations));
    }
}
