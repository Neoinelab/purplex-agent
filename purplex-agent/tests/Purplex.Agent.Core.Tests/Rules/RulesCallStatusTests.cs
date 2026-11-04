using System.Globalization;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Rules;

public sealed class RulesCallStatusTests
{
    // Scenario: AGT-001/S-11 호출 실패 상태 코드는 정해진 메시지가 된다
    [Theory]
    [Trait("Scenario", "AGT-001/S-11")]
    [InlineData(-1)]
    [InlineData(-2)]
    [InlineData(-3)]
    public void EnsureOk_FailureStatus_ThrowsCallFailedMessage(int status)
    {
        var statusText = status.ToString(CultureInfo.InvariantCulture);

        var exception = Assert.Throws<RulesLibraryException>(() => RulesCallStatus.EnsureOk(status));

        Assert.Equal($"규칙 해석 DLL 호출에 실패했습니다 (상태 {statusText})", exception.Message);
    }

    // Scenario: AGT-001/S-11 호출 실패 상태 코드는 정해진 메시지가 된다
    [Fact]
    [Trait("Scenario", "AGT-001/S-11")]
    public void EnsureOk_StatusZero_DoesNotThrow()
    {
        var exception = Record.Exception(() => RulesCallStatus.EnsureOk(0));

        Assert.Null(exception);
    }
}
