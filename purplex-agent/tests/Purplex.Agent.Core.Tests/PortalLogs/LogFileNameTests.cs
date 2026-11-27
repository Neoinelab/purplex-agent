using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>로그 파일 이름 틀과 내려받기 이름 검사(PORTAL-003 BR-32, BR-35, BR-36).</summary>
public sealed class LogFileNameTests
{
    private const string LogFolder = @"C:\ProgramData\PurpleXAgent\logs";

    private static LogFileNamePattern DefaultPattern() => LogFileNamePattern.From(Path.Combine(LogFolder, "agent-.log"));

    // Scenario: PORTAL-003/S-32 LogPath의 이름 틀로 로그 파일인지 판단한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-32")]
    [InlineData("agent-.log", "agent-20261119.log", LogFileKind.Log)]
    [InlineData("agent-.log", "AGENT-20261119.LOG", LogFileKind.Log)]
    [InlineData("agent-.log", "agent-20261117.log.gz", LogFileKind.Compressed)]
    [InlineData("agent-.log", "agent-20261119_001.log", LogFileKind.Log)]
    [InlineData("agent-.log", "agent-.log", LogFileKind.NotLog)]
    [InlineData("agent-.log", "agent-1.logx", LogFileKind.NotLog)]
    [InlineData("agent-.log", "agent-1.log.zip", LogFileKind.NotLog)]
    [InlineData("agent-.log", "notes.txt", LogFileKind.NotLog)]
    [InlineData("agent-.log", "ldap-hook.log", LogFileKind.NotLog)]
    [InlineData("purplex-.txt", "purplex-20261119.txt", LogFileKind.Log)]
    [InlineData("purplex-.txt", "purplex-20261119.txt.gz", LogFileKind.Compressed)]
    [InlineData("purplex-.txt", "agent-20261119.log", LogFileKind.NotLog)]
    public void Classify_NameAgainstLogPathPattern_GivesKind(string template, string name, LogFileKind expected)
    {
        var pattern = LogFileNamePattern.From(Path.Combine(LogFolder, template));

        var kind = pattern.Classify(name);

        Assert.Equal(expected, kind);
    }

    // Scenario: PORTAL-003/S-33 파일 이름 검사는 로그 폴더 바로 아래의 로그 파일만 통과시킨다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-33")]
    [InlineData("{}", "fileName is required")]
    [InlineData("""{"fileName":""}""", "fileName is required")]
    [InlineData("""{"fileName":7}""", "fileName is required")]
    [InlineData("""{"filename":"agent-20261119.log"}""", "fileName is required")]
    [InlineData("""{"fileName":"../appsettings.json"}""", "Invalid path: ../appsettings.json")]
    [InlineData("""{"fileName":"..\\..\\Windows\\win.ini"}""", @"Invalid path: ..\..\Windows\win.ini")]
    [InlineData("""{"fileName":"C:\\Windows\\win.ini"}""", @"Invalid path: C:\Windows\win.ini")]
    [InlineData("""{"fileName":"sub\\agent-20261119.log"}""", @"Invalid path: sub\agent-20261119.log")]
    [InlineData("""{"fileName":"agent-20261119.log:secret"}""", "Invalid path: agent-20261119.log:secret")]
    [InlineData("""{"fileName":".."}""", "Invalid path: ..")]
    [InlineData("""{"fileName":"appsettings.json"}""", "Invalid path: appsettings.json")]
    [InlineData("""{"fileName":"agent-\u0001.log"}""", @"Invalid path: agent-\u0001.log")]
    public void Check_BadFileName_RejectsWithTheRuleMessage(string data, string expectedMessage)
    {
        var check = LogDownloadName.Check(data, DefaultPattern());

        Assert.Null(check.FileName);
        Assert.Equal(expectedMessage, check.Failure);
    }

    // Scenario: PORTAL-003/S-33 파일 이름 검사는 로그 폴더 바로 아래의 로그 파일만 통과시킨다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-33")]
    public void Check_NameOver255Characters_RejectsWithNameCutAt256Units()
    {
        var name = "agent-" + new string('a', 300) + ".log";

        var check = LogDownloadName.Check(LogSamples.Content(LogSamples.DownloadRequest(name)), DefaultPattern());

        Assert.Null(check.FileName);
        Assert.StartsWith("Invalid path: agent-aaa", check.Failure, StringComparison.Ordinal);
        Assert.EndsWith("\u2026", check.Failure, StringComparison.Ordinal);
        Assert.Equal("Invalid path: ".Length + 256 + 1, check.Failure!.Length);
    }

    // Scenario: PORTAL-003/S-33 파일 이름 검사는 로그 폴더 바로 아래의 로그 파일만 통과시킨다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-33")]
    [InlineData("agent-20261119.log")]
    [InlineData("AGENT-20261119.LOG")]
    [InlineData("agent-20261117.log.gz")]
    public void Check_LogFileName_Passes(string name)
    {
        var data = LogSamples.Content(LogSamples.DownloadRequest(name));

        var check = LogDownloadName.Check(data, DefaultPattern());

        Assert.Null(check.Failure);
        Assert.Equal(name, check.FileName);
    }
}
