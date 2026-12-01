using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Commands;

/// <summary>
/// status 명령이 상태 파일 문제와 잘못된 사용을 표준 오류와 종료 코드 2로 알린다(HEALTH-001 BR-32, BR-35~BR-37, 4.3절).
/// 실제 명령 실행 경로(AgentProgram)를 돌리고 상태 파일은 임시 ProgramData의 <c>agent-status.json</c>이다.
/// </summary>
public sealed class StatusCommandTests : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    private string StatusPath => Path.Combine(_harness.ProgramDataDirectory, "agent-status.json");

    // Scenario: HEALTH-001/S-43 상태 파일을 읽어 보여 줄 수 없으면 표준 오류에 까닭을 쓰고 2로 끝낸다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-43")]
    [InlineData("missing", "상태 파일이 없습니다: {0}. 서비스가 실행 중인지 확인하세요")]
    [InlineData("not-json", "상태 파일 형식이 올바르지 않습니다: {0} (JSON이 아닙니다)")]
    [InlineData("no-agent-id", "상태 파일 형식이 올바르지 않습니다: {0} (agentId 없음)")]
    [InlineData("interval-text", "상태 파일 형식이 올바르지 않습니다: {0} (intervalSec 형이 다름)")]
    [InlineData("version-2", "상태 파일 형식 버전 2은(는) 이 명령이 읽지 못합니다: {0}")]
    public async Task Status_UnusableFile_WritesOneErrorLineAndExitsTwo(string file, string message)
    {
        GivenStatusFile(file);

        var exitCode = await _harness.RunAsync("status");

        Assert.Equal(2, exitCode);
        Assert.Equal([string.Format(System.Globalization.CultureInfo.InvariantCulture, message, StatusPath)], _harness.Captured.ErrorLines);
        Assert.Empty(_harness.Captured.OutputLines);
    }

    // Scenario: HEALTH-001/S-43 상태 파일을 읽어 보여 줄 수 없으면 표준 오류에 까닭을 쓰고 2로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-43")]
    public async Task Status_FileLockedWithoutSharing_WritesUnreadableLineAndExitsTwo()
    {
        File.WriteAllBytes(StatusPath, HealthSamples.FileBytes("agent-status-running.json"));
        int exitCode;
        using (new FileStream(StatusPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            exitCode = await _harness.RunAsync("status");
        }

        Assert.Equal(2, exitCode);
        var line = Assert.Single(_harness.Captured.ErrorLines);
        Assert.StartsWith($"상태 파일을 읽을 수 없습니다: {StatusPath} (", line, StringComparison.Ordinal);
        Assert.Empty(_harness.Captured.OutputLines);
    }

    // Scenario: HEALTH-001/S-43 상태 파일을 읽어 보여 줄 수 없으면 표준 오류에 까닭을 쓰고 2로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-43")]
    public async Task Status_FailFile_PrintsStatusFirstAndExitsOneWithoutReadingSettings()
    {
        File.WriteAllBytes(StatusPath, HealthSamples.FileBytes("agent-status-fail.json"));
        _harness.EnvironmentVariables["PURPLEX_Agent__ProtectionMode"] = "이 값은 설정을 읽으면 오류가 된다";

        // 예시 파일 시각(09:00:30Z) 직후로 시계를 맞춰 오래됨 경고가 끼지 않게 한다.
        var clock = new ManualTimeProvider();
        clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 31, TimeSpan.Zero));
        var exitCode = await _harness.RunWithServicesAsync(services => services.AddSingleton<TimeProvider>(clock), "status");

        Assert.Equal(1, exitCode);
        Assert.Equal(["status: fail", "reason: Collector disconnected: WebSocket", "reason: Queue full 상태로 데이터 전송 불가"], _harness.Captured.OutputLines.Take(3));
        Assert.Empty(_harness.Captured.ErrorLines);
        Assert.Equal([StatusPath], Directory.GetFiles(_harness.Workspace.Root, "*", SearchOption.AllDirectories));
    }

    // Scenario: HEALTH-001/S-44 status 뒤에 인수가 더 있으면 잘못된 사용이다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-44")]
    public async Task Status_ExtraArgument_PrintsHelpToStandardErrorAndExitsTwo()
    {
        var exitCode = await _harness.RunAsync("status", "now");

        Assert.Equal(2, exitCode);
        Assert.Contains("        purplex-agent status", _harness.Captured.ErrorLines);
        Assert.Empty(_harness.Captured.OutputLines);
    }

    private void GivenStatusFile(string file)
    {
        var running = HealthSamples.FileText("agent-status-running.json");
        var text = file switch
        {
            "missing" => null,
            "not-json" => "not json",
            "no-agent-id" => running.Replace("\"agentId\":\"DC01\",", string.Empty, StringComparison.Ordinal),
            "interval-text" => running.Replace("\"intervalSec\":30", "\"intervalSec\":\"30\"", StringComparison.Ordinal),
            "version-2" => running.Replace("\"formatVersion\":1", "\"formatVersion\":2", StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(file)),
        };
        if (text is not null)
        {
            File.WriteAllBytes(StatusPath, HealthSamples.Utf8(text));
        }
    }
}
