using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>log_runtime 요청 읽기와 새 줄 뽑기(PORTAL-003 BR-18, BR-24~BR-26).</summary>
public sealed class LogRuntimeTests
{
    private const string LinesRange = "lines는 1~5000 사이의 정수여야 합니다";
    private const string Today = "agent-20261119.log";

    private static string Content(string requestJson) => LogSamples.Content(requestJson);

    // Scenario: PORTAL-003/S-14 lines 값이 없으면 200이고 1~5000 정수만 받는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-14")]
    [InlineData("""{"messageType":"log_runtime"}""", 200)]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":1}}""", 1)]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":5000}}""", 5000)]
    public void Read_NoLinesOrIntegerInRange_GivesLineCount(string request, int expected)
    {
        var read = LogRuntimeRequest.Read(Content(request));

        Assert.Null(read.Failure);
        Assert.Equal(expected, read.Lines);
    }

    // Scenario: PORTAL-003/S-14 lines 값이 없으면 200이고 1~5000 정수만 받는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-14")]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":0}}""")]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":5001}}""")]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":"10"}}""")]
    [InlineData("""{"messageType":"log_runtime","data":{"lines":2.5}}""")]
    public void Read_LinesOutOfRangeOrNotInteger_FailsWithR4(string request)
    {
        var read = LogRuntimeRequest.Read(Content(request));

        Assert.Equal(LinesRange, read.Failure);
    }

    // Scenario: PORTAL-003/S-19 지난 위치 뒤의 줄바꿈으로 끝난 줄만 새 줄이다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-19")]
    [InlineData("x\r\ny\r\n", new[] { "x", "y" }, 6)]
    [InlineData("x\r\nyy", new[] { "x" }, 3)]
    [InlineData("yy", new string[0], 0)]
    [InlineData("\r\n\r\nz\n", new[] { "z" }, 6)]
    public void Poll_BytesAfterPosition_TakesOnlyNewlineTerminatedLines(string appended, string[] expectedLines, int advanced)
    {
        var folder = new FakeLogFolder();
        folder.Put(Today, "old\n" + appended);
        var tail = new LiveLogTail(Today, 4);

        var lines = tail.Poll(folder);

        Assert.Equal(expectedLines, lines);
        Assert.Equal(4 + advanced, tail.Position);
    }

    // Scenario: PORTAL-003/S-19 지난 위치 뒤의 줄바꿈으로 끝난 줄만 새 줄이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-19")]
    public void Poll_MoreThanHundredNewLines_KeepsLastHundredAndMovesToEnd()
    {
        var folder = new FakeLogFolder();
        var text = string.Concat(Enumerable.Range(1, 150).Select(number => $"line-{number}\r\n"));
        folder.Put(Today, text);
        var tail = new LiveLogTail(Today, 0);

        var lines = tail.Poll(folder);

        Assert.Equal(Enumerable.Range(51, 100).Select(number => $"line-{number}"), lines);
        Assert.Equal(text.Length, tail.Position);
    }

    // Scenario: PORTAL-003/S-20 최근 파일이 바뀌거나 줄어들면 정해진 곳부터 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-20")]
    public void Poll_RecentFileChanged_ReadsRestOfOldFileAsLinesThenNewFileFromStart()
    {
        var folder = new FakeLogFolder();
        folder.Put(Today, "p\nq");
        folder.Put("agent-20261120.log", "r\n");
        var tail = new LiveLogTail(Today, 0);

        var lines = tail.Poll(folder);

        Assert.Equal(["p", "q", "r"], lines);
        Assert.Equal("agent-20261120.log", tail.FileName);
        Assert.Equal(2, tail.Position);
    }

    // Scenario: PORTAL-003/S-20 최근 파일이 바뀌거나 줄어들면 정해진 곳부터 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-20")]
    public void Poll_FileShorterThanPosition_ReadsFromStart()
    {
        var folder = new FakeLogFolder();
        folder.Put(Today, "s\nt\n");
        var tail = new LiveLogTail(Today, 100);

        var lines = tail.Poll(folder);

        Assert.Equal(["s", "t"], lines);
        Assert.Equal(4, tail.Position);
    }
}
