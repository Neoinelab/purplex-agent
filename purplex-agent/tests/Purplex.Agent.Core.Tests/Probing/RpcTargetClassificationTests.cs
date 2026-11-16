using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

public sealed class RpcTargetClassificationTests
{
    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Theory]
    [Trait("Scenario", "RPC-002/S-63")]
    [InlineData(true, ProcessClass.Missing)]
    [InlineData(false, null)]
    [InlineData(null, ProcessClass.Unreadable)]
    public void Classify_RuleAccessKnowledge_MatchesProtectionScope(bool? canReceiveRules, ProcessClass? expected)
    {
        var detail = ProbeSamples.Missing() with { CanReceiveRules = canReceiveRules };

        var actual = ProcessClassifier.Classify(detail, "purplex-rpc.dll");

        Assert.Equal(expected, actual);
    }

    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Fact]
    [Trait("Scenario", "RPC-002/S-63")]
    public void Classify_DllAlreadyVisibleWithUnknownToken_RemainsInjected()
    {
        var detail = ProbeSamples.Injected() with { CanReceiveRules = null, IsProtected = null, IsWow64 = null };

        var actual = ProcessClassifier.Classify(detail, "purplex-rpc.dll");

        Assert.Equal(ProcessClass.Injected, actual);
    }

    // Scenario: RPC-002/S-64 모르는 대상 정보가 있으면 주입하지 않는다
    [Theory]
    [Trait("Scenario", "RPC-002/S-64")]
    [InlineData(true)]
    [InlineData(false)]
    public void Classify_ProtectionOrBitnessUnknown_IsUnreadable(bool protectionUnknown)
    {
        var detail = protectionUnknown
            ? ProbeSamples.Missing() with { IsProtected = null }
            : ProbeSamples.Missing() with { IsWow64 = null };

        var actual = ProcessClassifier.Classify(detail, "purplex-rpc.dll");

        Assert.Equal(ProcessClass.Unreadable, actual);
    }
}
