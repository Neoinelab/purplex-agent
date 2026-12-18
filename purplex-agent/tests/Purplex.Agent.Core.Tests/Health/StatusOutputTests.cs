using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// status 명령의 출력 글자와 종료 코드(HEALTH-001 BR-33~BR-35, 4.3절).
/// 계약(Core.Health): <c>StatusCommandOutput.Render(StatusFileContent(string Path, byte[] Bytes), DateTimeOffset now)</c>가
/// <c>StatusCommandResult(IReadOnlyList&lt;string&gt; OutputLines, IReadOnlyList&lt;string&gt; ErrorLines, int ExitCode)</c>를 돌려준다.
/// </summary>
public sealed class StatusOutputTests
{
    private const string FilePath = @"C:\ProgramData\PurpleXAgent\agent-status.json";
    private const string ExampleStamp = "\"timestamp\":\"2026-12-01T09:00:30Z\"";

    private static StatusCommandResult Render(string json, DateTimeOffset now) =>
        StatusCommandOutput.Render(new StatusFileContent(FilePath, HealthSamples.Utf8(json)), now);

    private static string RunningFile(string status = "running") =>
        HealthSamples.FileText("agent-status-running.json").Replace("\"status\":\"running\"", $"\"status\":\"{status}\"", StringComparison.Ordinal);

    // Scenario: HEALTH-001/S-43 지원하지 않는 형식 버전은 표준 오류 한 줄과 종료 코드 2로 알린다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-43")]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    public void Render_UnsupportedVersion_WritesOnlyErrorAndExitsTwo(int version)
    {
        var json = RunningFile().Replace("\"formatVersion\":1", $"\"formatVersion\":{version}", StringComparison.Ordinal);

        var result = Render(json, HealthSamples.ExampleTimestamp);

        Assert.Empty(result.OutputLines);
        Assert.Equal([$"상태 파일 형식 버전 {version}은(는) 이 명령이 읽지 못합니다: {FilePath}"], result.ErrorLines);
        Assert.Equal(2, result.ExitCode);
    }

    // Scenario: HEALTH-001/S-39 fail 상태 파일을 예시 출력대로 보여 주고 1로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-39")]
    public void Render_FailExampleTwelveSecondsLater_MatchesExampleOutputAndExitsOne()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 0, 42, TimeSpan.Zero);

        var result = Render(HealthSamples.FileText("agent-status-fail.json"), now);

        Assert.Equal(HealthSamples.FileLines("status-output-fail.txt"), result.OutputLines);
        Assert.Empty(result.ErrorLines);
        Assert.Equal(1, result.ExitCode);
    }

    // Scenario: HEALTH-001/S-40 새 running 상태 파일이면 경고와 사유 줄 없이 0으로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-40")]
    public void Render_FreshRunningFile_HasNoWarningOrReasonLinesAndExitsZero()
    {
        var now = HealthSamples.ExampleTimestamp.AddSeconds(5);

        var result = Render(RunningFile(), now);

        Assert.Equal("status: running", result.OutputLines[0]);
        Assert.DoesNotContain(result.OutputLines, line => line.StartsWith("warning:", StringComparison.Ordinal) || line.StartsWith("reason:", StringComparison.Ordinal));
        Assert.Contains("timestamp: 2026-12-01T09:00:30Z (5초 전)", result.OutputLines);
        Assert.Contains("portalConnected: true", result.OutputLines);
        Assert.Equal(0, result.ExitCode);
    }

    // Scenario: HEALTH-001/S-41 지난 시간이 intervalSec의 3배를 넘으면 오래된 상태 파일이다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-41")]
    [InlineData("running", 90, "agentId: DC01", 0)]
    [InlineData("running", 91, "warning: 상태 파일이 91초 동안 갱신되지 않았습니다 (기준 90초). 서비스가 멈췄거나 응답하지 않을 수 있습니다", 1)]
    [InlineData("off", 1000, "agentId: DC01", 1)]
    public void Render_AgeAgainstThreeIntervals_DecidesStalenessAndExitCode(string status, int age, string second, int code)
    {
        var now = HealthSamples.ExampleTimestamp.AddSeconds(age).AddMilliseconds(900);

        var result = Render(RunningFile(status), now);

        Assert.Equal($"status: {status}", result.OutputLines[0]);
        Assert.Equal(second, result.OutputLines[1]);
        Assert.Equal(code, result.ExitCode);
    }

    // Scenario: HEALTH-001/S-42 빈 글자·미래 시각·모르는 키를 정해진 대로 다룬다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-42")]
    public void Render_EmptyTextFutureStampAndExtraKey_FollowsOutputRules()
    {
        var json = RunningFile()
            .Replace("\"lastEventAt\":\"2026-12-01T09:00:29Z\"", "\"lastEventAt\":\"\"", StringComparison.Ordinal)
            .Replace("\"rpcMissingCount\":0}", "\"rpcMissingCount\":0,\"extraField\":\"x\"}", StringComparison.Ordinal);
        Assert.Contains(ExampleStamp, json, StringComparison.Ordinal);
        var now = HealthSamples.ExampleTimestamp.AddSeconds(-3);

        var result = Render(json, now);

        Assert.Contains("lastEventAt: -", result.OutputLines);
        Assert.Single(result.OutputLines, line => line.StartsWith("timestamp: ", StringComparison.Ordinal) && line.EndsWith(" (0초 전)", StringComparison.Ordinal));
        Assert.DoesNotContain(result.OutputLines, line => line.Contains("extraField", StringComparison.Ordinal));
        Assert.Equal(0, result.ExitCode);
    }
}
