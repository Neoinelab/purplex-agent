using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>log_level_change 요청을 판단하는 규칙(PORTAL-003 BR-4, BR-10, BR-11, BR-13).</summary>
public sealed class LogLevelHandlerTests
{
    private const string MissingLevel = "level 필드가 없습니다. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.";

    private static string DiskText(int used, int threshold) =>
        $"디스크 사용률 {used}% >= {threshold}%. DEBUG 전환이 차단되었습니다.";

    private static (PortalLogReply Reply, FakeLogLevelControl Control) Decide(string request, double used, int threshold)
    {
        var control = new FakeLogLevelControl(AgentLogLevel.Information);
        var handler = new LogLevelHandler(control, new FakeLogDrive(used), threshold);
        return (handler.Handle(LogSamples.Content(request)), control);
    }

    // Scenario: PORTAL-003/S-06 level 필드가 없으면 R2로 거부한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-06")]
    [InlineData("""{"messageType":"log_level_change"}""")]
    [InlineData("""{"messageType":"log_level_change","data":{}}""")]
    [InlineData("""{"messageType":"log_level_change","data":{"level":""}}""")]
    [InlineData("""{"messageType":"log_level_change","data":{"level":3}}""")]
    [InlineData("""{"messageType":"log_level_change","data":{"Level":"DEBUG"}}""")]
    [InlineData("""{"messageType":"log_level_change","data":"DEBUG"}""")]
    public void Handle_NoUsableLevelField_RejectsWithR2AndKeepsLevel(string request)
    {
        var (reply, control) = Decide(request, used: 10, threshold: 95);

        var payload = Assert.Single(reply.Payloads);
        Assert.Equal((false, MissingLevel), LogSamples.Header(payload));
        var parsed = LogSamples.Parse(payload);
        Assert.Equal("INFO", parsed.GetProperty("previous").GetString());
        Assert.Equal("INFO", parsed.GetProperty("current").GetString());
        Assert.Equal(AgentLogLevel.Information, control.Current);
    }

    // Scenario: PORTAL-003/S-06 level 필드가 없으면 R2로 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-06")]
    public void Handle_LevelAtTopOfMessage_IsReadLikeDataLevel()
    {
        var (reply, control) = Decide("""{"messageType":"log_level_change","level":"DEBUG"}""", used: 10, threshold: 95);

        Assert.True(LogSamples.Header(Assert.Single(reply.Payloads)).Success);
        Assert.Equal(AgentLogLevel.Debug, control.Current);
    }

    // Scenario: PORTAL-003/S-07 로그 드라이브 사용률의 정수가 기준 이상이면 DEBUG 전환을 거부한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-07")]
    [InlineData(94.99, 95, "DEBUG", true, 0)]
    [InlineData(95.0, 95, "DEBUG", false, 95)]
    [InlineData(99.6, 95, "DEBUG", false, 99)]
    [InlineData(92.0, 90, "DEBUG", false, 92)]
    [InlineData(99.6, 95, "INFO", true, 0)]
    [InlineData(100.0, 100, "DEBUG", false, 100)]
    public void Handle_DiskUsageVersusThreshold_AllowsOrRejectsDebug(double used, int threshold, string level, bool allowed, int shown)
    {
        var (reply, control) = Decide(LogSamples.LevelRequest(level), used, threshold);

        var (success, message) = LogSamples.Header(Assert.Single(reply.Payloads));
        Assert.Equal(allowed, success);
        Assert.Equal(allowed ? string.Empty : DiskText(shown, threshold), message);
        var expected = !allowed ? AgentLogLevel.Information : level == "DEBUG" ? AgentLogLevel.Debug : AgentLogLevel.Information;
        Assert.Equal(expected, control.Current);
    }
}
