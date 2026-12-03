using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 빈 서비스는 시작·종료를 날짜별 로그 파일에 남긴다. 대체: 환경 변수·실행 파일 폴더·컴퓨터 이름·콘솔(주입). 호스트는 프로세스 안에서 시작하고 취소 토큰으로 멈춘다.</summary>
public sealed class HostLoggingFeature : IDisposable
{
    private const string StartLinePattern =
        @"^(?<date>\d{4}-\d{2}-\d{2}) \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[INF\] 에이전트를 시작합니다 \(에이전트 ID DC01, 프로필 Local, 보호 모드 Both\)$";

    private const string HostErrorLinePattern =
        @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[ERR\] probe-host-error-42$";

    private static readonly string[] FrameworkStatusPhrases =
    [
        "Hosting starting", "Hosting started", "Hosting stopping", "Hosting stopped",
        "Application started", "Application is shutting down",
    ];

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();

    // Scenario: AGT-001/S-27 호스트 시작과 정상 종료가 로그에 남는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-27")]
    public async Task StartAndNormalStop_AreWrittenToTheDailyLogFile()
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(0, exitCode);
        var file = ThenExactlyOneDailyLogFileExists();
        ThenStartLineIsFollowedByStopLine(file);
    }

    // Scenario: AGT-001/S-28 LogLevel보다 낮은 줄은 쓰지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-28")]
    public async Task LogLevelWarning_WritesNoInformationOrDebugLines()
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        GivenEnvironmentVariable("PURPLEX_Agent__LogLevel", "Warning");
        GivenEnvironmentVariable("PURPLEX_Agent__NotARealKey", "1");
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(0, exitCode);
        var lines = LogFiles.AllLinesIn(LogFolder());
        Assert.Contains(lines, line => line.Contains("[WRN]", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("[INF]", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("[DBG]", StringComparison.Ordinal));
    }

    // Scenario: AGT-001/S-40 프레임워크(Microsoft.*) 범주의 Warning 미만 로그는 에이전트 로그에 쓰지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-40")]
    public async Task FrameworkStatusLines_AreNotWrittenEvenAtDebugLevel()
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        GivenEnvironmentVariable("PURPLEX_Agent__LogLevel", "Debug");
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(0, exitCode);
        var lines = LogFiles.AllLinesIn(LogFolder());
        foreach (var phrase in FrameworkStatusPhrases)
        {
            Assert.DoesNotContain(lines, line => line.Contains(phrase, StringComparison.Ordinal));
        }

        Assert.Contains(lines, line => line.Contains("에이전트를 시작합니다", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("에이전트를 멈춥니다", StringComparison.Ordinal));
    }

    // Scenario: AGT-001/S-29 로그 파일을 열 수 없어도 호스트는 돈다
    [Fact]
    [Trait("Scenario", "AGT-001/S-29")]
    public async Task UnopenableLogFile_HostStillRunsAndReportsOnceToStandardError()
    {
        // Given
        _harness.Workspace.Write("blocker.txt", "not a folder");
        var logPath = _harness.Workspace.PathOf(Path.Combine("blocker.txt", "logs", "agent-.log"));
        GivenEnvironmentVariable("PURPLEX_Agent__LogPath", logPath);
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(0, exitCode);
        var reports = _harness.Captured.ErrorLines
            .Where(line => line.StartsWith($"로그 파일을 열 수 없습니다: {logPath} (", StringComparison.Ordinal));
        Assert.Single(reports);
    }

    // Scenario: AGT-001/S-41 LogLevel=Error면 프레임워크 범주의 Warning 줄도 쓰지 않는다
    [Theory]
    [InlineData("Microsoft.Extensions.Hosting.Internal.Host")]
    [InlineData("System.Net.Http.HttpClient")]
    [Trait("Scenario", "AGT-001/S-41")]
    public void LogLevelError_FrameworkCategoryWarningLineIsNotWritten(string category)
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        GivenEnvironmentVariable("PURPLEX_Agent__LogLevel", "Error");
        // When
        WhenHostLoggerOfCategoryWrites(category, logger =>
        {
            logger.LogWarning("probe-warn-41");
            logger.LogError("probe-error-41");
        });
        // Then
        var lines = LogFiles.AllLinesIn(LogFolder());
        Assert.DoesNotContain(lines, line => line.Contains("probe-warn-41", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("[WRN]", StringComparison.Ordinal));
        Assert.Single(lines, line => line.EndsWith("[ERR] probe-error-41", StringComparison.Ordinal));
    }

    // Scenario: AGT-001/S-42 호스트(프레임워크) 범주의 Error 줄은 에이전트 로그 파일에 남는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-42")]
    public void HostCategoryErrorLine_IsWrittenToTheAgentLogFile()
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        // When
        WhenHostLoggerOfCategoryWrites("Microsoft.Hosting.Lifetime", logger => logger.LogError("probe-host-error-42"));
        // Then
        var file = Assert.Single(LogFiles.FilesIn(LogFolder()));
        Assert.Matches(@"^agent-\d{8}\.log$", Path.GetFileName(file));
        Assert.Single(LogFiles.LinesOf(file), line => Regex.IsMatch(line, HostErrorLinePattern));
    }

    // Scenario: LOG-001/S-42 에이전트 로그 파일을 열고 하루를 넘겨 써도 오래된 날짜 파일은 그대로 남는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-42")]
    public void OpenAndWrite_SixtyOneOldDatedFiles_AreAllLeftInPlace()
    {
        // Given
        GivenLogPathBelowFolderThatDoesNotExistYet();
        var folder = LogFolder();
        Directory.CreateDirectory(folder);
        var oldNames = Enumerable.Range(0, 61).Select(day => $"agent-{new DateTime(2026, 10, 1).AddDays(day):yyyyMMdd}.log").ToList();
        oldNames.ForEach(name => File.WriteAllText(Path.Combine(folder, name), "옛 로그\n"));
        // When
        using (var session = new AgentLogOpener(_harness.Captured.Streams, TimeProvider.System).Open(Path.Combine(folder, "agent-.log"), AgentLogLevel.Information))
        {
            new SerilogAgentLog(session.Logger).Information("오늘 첫 줄");
        }

        // Then
        var names = Directory.GetFiles(folder).Select(path => Path.GetFileName(path)).ToList();
        Assert.All(oldNames, name => Assert.Contains(name, names));
        Assert.All(oldNames, name => Assert.Equal("옛 로그\n", File.ReadAllText(Path.Combine(folder, name))));
        Assert.Contains($"agent-{DateTime.Now:yyyyMMdd}.log", names);
    }

    public void Dispose() => _harness.Dispose();

    private void WhenHostLoggerOfCategoryWrites(string category, Action<ILogger> write)
    {
        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        var settings = Assert.IsType<AgentSettings>(loaded.Settings);

        // 파일은 호스트와 로그 세션을 모두 닫은 뒤에 읽는다.
        using (var session = new AgentLogOpener(_harness.Captured.Streams, TimeProvider.System).Open(settings.LogPath, settings.LogLevel))
        using (var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, session.Logger))
        {
            write(host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(category));
        }
    }

    private string LogFolder() => _harness.Workspace.PathOf("logs");

    private void GivenLogPathBelowFolderThatDoesNotExistYet() =>
        GivenEnvironmentVariable("PURPLEX_Agent__LogPath", Path.Combine(LogFolder(), "agent-.log"));

    private void GivenEnvironmentVariable(string name, string value) => _harness.EnvironmentVariables[name] = value;

    private Task<int> WhenHostRuns() => _harness.RunHostUntilStoppedAsync();

    private string ThenExactlyOneDailyLogFileExists()
    {
        var file = Assert.Single(LogFiles.FilesIn(LogFolder()));
        Assert.Matches(@"^agent-\d{8}\.log$", Path.GetFileName(file));
        return file;
    }

    private static void ThenStartLineIsFollowedByStopLine(string file)
    {
        var lines = LogFiles.LinesOf(file);
        var startIndex = Array.FindIndex(lines, line => Regex.IsMatch(line, StartLinePattern));
        Assert.True(startIndex >= 0, "시작 줄이 없습니다");
        var date = Regex.Match(lines[startIndex], StartLinePattern).Groups["date"].Value.Replace("-", string.Empty, StringComparison.Ordinal);
        Assert.Equal($"agent-{date}.log", Path.GetFileName(file));
        Assert.Contains(lines.Skip(startIndex + 1), line => line.EndsWith("[INF] 에이전트를 멈춥니다", StringComparison.Ordinal));
    }
}
