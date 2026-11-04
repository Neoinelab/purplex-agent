using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.NativeDeclaration;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class NativeDeclarationRuleTests
{
    // Scenario: HAR-001/S-19 선언 타입 이름으로 P/Invoke 위치를 판정한다
    [Theory]
    [Trait("Scenario", "HAR-001/S-19")]
    [InlineData(typeof(NativeMethods), false)]
    [InlineData(typeof(SampleNativeMethods), false)]
    [InlineData(typeof(SampleNativeMethods.Inner), false)]
    [InlineData(typeof(GeneratedNativeMethods), false)]
    [InlineData(typeof(NativeMethodsHelper), true)]
    [InlineData(typeof(DirectWrapper), true)]
    [InlineData(typeof(GeneratedWrapper), true)]
    public void Check_PlatformInvokeDeclaration_AllowedOnlyUnderNativeMethodsName(Type sample, bool reported)
    {
        var scope = SampleScopes.TypeTree(sample);

        var violations = NativeDeclarationRule.Check(scope);

        Assert.Equal(reported ? [Keys.Of(sample, "::Ping")] : [], Keys.From(violations));
    }
}
