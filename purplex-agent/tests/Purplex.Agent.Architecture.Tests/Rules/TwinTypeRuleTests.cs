using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.TwinTypes.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class TwinTypeRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.TwinTypes";

    [Fact]
    [Trait("Scenario", "HAR-001/S-31")]
    public void Check_SameNeutralNameAndOverlappingMembers_ReportsPairsWithSimilarity()
    {
        var scope = SampleScopes.Namespace(Samples + ".Breaking");

        var violations = TwinTypeRule.Check(scope);

        Assert.Equal(
            [
                new Violation($"{typeof(ILdapSink).FullName} ~ {typeof(IRpcSink).FullName}", "유사도 1.00"),
                new Violation($"{typeof(LdapEventCounter).FullName} ~ {typeof(RpcEventCounter).FullName}", "유사도 0.80"),
            ],
            violations);
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-32")]
    public void Check_GrpcLowOverlapRecordsEnumsNestedAndEmpty_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = TwinTypeRule.Check(scope);

        Assert.Empty(violations);
    }

    [Theory]
    [Trait("Scenario", "HAR-001/S-32")]
    [InlineData("IGrpcSender", "IGrpcSender", false)]
    [InlineData("RPCClient", "Client", true)]
    [InlineData("LdapReader`1", "Reader", true)]
    public void NeutralName_SplitsWordsAndDropsMarkers(string simpleName, string neutral, bool marked)
    {
        var words = TypeNameWords.Of(simpleName);

        Assert.Equal((neutral, marked), (words.Neutral, words.HasMarker));
    }
}
