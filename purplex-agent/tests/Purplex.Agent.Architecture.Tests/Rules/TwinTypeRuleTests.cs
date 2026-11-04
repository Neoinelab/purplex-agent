using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.TwinTypes.Breaking;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class TwinTypeRuleTests
{
    private const string Samples = "Purplex.Agent.Architecture.Tests.Samples.TwinTypes";

    // Scenario: HAR-001/S-31 중립 이름이 같고 멤버가 많이 겹치는 짝을 잡는다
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

    // Scenario: HAR-001/S-32 짝이 아니거나 겹침이 적거나 대상이 아닌 타입은 허용된다
    [Fact]
    [Trait("Scenario", "HAR-001/S-32")]
    public void Check_GrpcLowOverlapRecordsEnumsNestedAndEmpty_ReportsNothing()
    {
        var scope = SampleScopes.Namespace(Samples + ".Conforming");

        var violations = TwinTypeRule.Check(scope);

        Assert.Empty(violations);
    }

    // Scenario: HAR-001/S-32 짝이 아니거나 겹침이 적거나 대상이 아닌 타입은 허용된다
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
