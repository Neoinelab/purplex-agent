using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Rules;

public sealed class RulesAbiTests
{
    [Fact]
    [Trait("Scenario", "AGT-001/S-10")]
    public void Verify_ReportedVersionTwo_ThrowsMismatchMessage()
    {
        var exception = Assert.Throws<RulesLibraryException>(() => RulesAbi.Verify(2));

        Assert.Equal("purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 2)", exception.Message);
    }
}
