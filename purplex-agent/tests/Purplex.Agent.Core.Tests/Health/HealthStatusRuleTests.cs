using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 상태와 메시지를 만드는 규칙 하나(HEALTH-001 BR-2, PORTAL-001 BR-47).
/// 계약(Core.Health): <c>HealthStatusLine(string Status, string Message)</c>, <c>HealthStatusLine.From(IReadOnlyList&lt;string&gt;)</c>, <c>HealthStatusLine.Off</c>.
/// </summary>
public sealed class HealthStatusRuleTests
{
    private const string Portal = "Collector disconnected: WebSocket";
    private const string LdapFull = "Queue full 상태로 데이터 전송 불가";

    // 사유 여러 개는 '|'로 이어 넘긴다. 빈 글자는 사유 없음이다.
    // Scenario: HEALTH-001/S-03 사유 목록으로 상태와 메시지를 만든다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-03")]
    [InlineData("", "running", "")]
    [InlineData(Portal, "fail", Portal)]
    [InlineData(Portal + "|" + LdapFull, "fail", Portal + "; " + LdapFull)]
    public void From_Reasons_MakesStatusAndMessage(string joined, string status, string message)
    {
        var reasons = joined.Split('|', StringSplitOptions.RemoveEmptyEntries);

        var line = HealthStatusLine.From(reasons);

        Assert.Equal((status, message), (line.Status, line.Message));
    }

    // Scenario: HEALTH-001/S-03 사유 목록으로 상태와 메시지를 만든다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-03")]
    public void Off_IsGracefulShutdown()
    {
        Assert.Equal(("off", "graceful shutdown"), (HealthStatusLine.Off.Status, HealthStatusLine.Off.Message));
    }
}
