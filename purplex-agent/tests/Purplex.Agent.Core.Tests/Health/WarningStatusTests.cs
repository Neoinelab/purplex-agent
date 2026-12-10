using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>실패 사유와 경고 사유로 정하는 상태와, <c>warn</c>이 보이는 곳(PORTAL-004 BR-13~BR-15).</summary>
public sealed class WarningStatusTests
{
    private const string Waiting = "LDAP rule config not updated: waiting";
    private const string NoResponse = "LDAP rule config not updated: no_response";
    private const string Rejection = "LDAP rules not applied by hook: DLL이 거부함 (일련번호 8, 해시 h): x";
    private const string Label = "규칙 갱신 실패: ";
    private const string Disconnected = "Collector disconnected: WebSocket";

    // Scenario: PORTAL-004/S-10 실패가 있으면 fail, 경고만 있으면 warn, 없으면 running이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-10")]
    [InlineData("none", "running", "")]
    [InlineData("waiting", "warn", Waiting)]
    [InlineData("no_response+portal", "fail", Label + NoResponse + "; " + Disconnected)]
    [InlineData("rejection+no_response", "warn", Label + Rejection + "; " + Label + NoResponse)]
    public void From_FailureAndWarningReasons_MakesStatusAndMessage(string on, string status, string message)
    {
        var reasons = new StatusReasons(new ListAgentLog());
        if (on == "waiting")
        {
            reasons.Set(StatusReasonSlot.RulesApplyWarning, Waiting);
        }

        if (on.Contains("no_response", StringComparison.Ordinal))
        {
            reasons.Set(StatusReasonSlot.RulesApplyWarning, NoResponse);
        }

        if (on.Contains("portal", StringComparison.Ordinal))
        {
            reasons.Set(StatusReasonSlot.PortalConnection, Disconnected);
        }

        if (on.Contains("rejection", StringComparison.Ordinal))
        {
            reasons.Set(StatusReasonSlot.RulesNotApplied, Rejection);
        }

        var line = HealthStatusLine.From(reasons.Current);

        Assert.Equal((status, message), (line.Status, line.Message));
    }

    // Scenario: PORTAL-004/S-12 경고만 켜진 heartbeat의 바이트가 계약 예시와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-12")]
    public void Heartbeat_OnlyWarningReason_EqualsFixtureBytes()
    {
        var text = PortalMessages.Heartbeat(PortalSamples.Identity, PortalSamples.Report(0, NoResponse));

        Assert.Equal(PortalSamples.Utf8(PortalSamples.Fixture("heartbeat-warn.agent.json")), PortalSamples.Utf8(text));
    }

    // Scenario: PORTAL-004/S-13 경고만 켜진 상태 파일의 바이트가 계약 예시와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-13")]
    public void Write_OnlyWarningReason_EqualsFixtureBytesWithFormatVersionOne()
    {
        var line = HealthStatusLine.From([NoResponse]);
        var health = HealthSamples.Running with { Status = line.Status, Message = line.Message, Reasons = [NoResponse] };

        var bytes = AgentHealthDocument.Write(health);

        Assert.Equal(HealthSamples.FileBytes("agent-status-warn.json"), bytes);
        Assert.Contains("\"formatVersion\":1,", System.Text.Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    // Scenario: PORTAL-004/S-14 status 명령은 warn 상태 파일을 보여 주고 종료 코드 1로 끝난다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-14")]
    public void Render_WarnStatusFile_ShowsWarnAndReasonAndExitsOne()
    {
        var file = new StatusFileContent("agent-status.json", HealthSamples.FileBytes("agent-status-warn.json"));

        var result = StatusCommandOutput.Render(file, HealthSamples.ExampleTimestamp.AddSeconds(10));

        Assert.Equal(["status: warn", "reason: " + NoResponse], result.OutputLines.Take(2));
        Assert.DoesNotContain(result.OutputLines, line => line.StartsWith("warning:", StringComparison.Ordinal));
        Assert.Equal(1, result.ExitCode);
        var metrics = System.Text.Encoding.UTF8.GetString(MetricsText.Write(new HealthMetricFigures(12, 0, 0, 0)));
        Assert.Equal(HealthSamples.FileText("metrics.txt") + "\n", metrics);
        Assert.DoesNotContain("warn", metrics, StringComparison.Ordinal);
    }
}
