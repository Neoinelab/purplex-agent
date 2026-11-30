using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>log_file_list의 파일 고르기, 순서, 시각 형식(PORTAL-003 BR-31, BR-32).</summary>
public sealed class LogFileListTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static (string Name, string Date, long Size)[] FilesOf(string payload) => [.. LogSamples.Parse(payload).GetProperty("files")
        .EnumerateArray()
        .Select(file => (file.GetProperty("fileName").GetString()!, file.GetProperty("fileDate").GetString()!, file.GetProperty("fileSize").GetInt64()))];

    // Scenario: PORTAL-003/S-28 로그 폴더 바로 아래의 로그 파일만 목록에 든다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-28")]
    public void Handle_FolderWithMixedFiles_ListsOnlyLogFilesDirectlyBelow()
    {
        _folder.Write("agent-20261117.log.gz", "gz");
        _folder.Write("agent-20261118.log", "eighteen\n");
        _folder.Write("agent-20261119.log", "nineteen-with-more\n");
        _folder.Write("agent-1.logx", "no");
        _folder.Write("notes.txt", "no");
        _folder.Write(Path.Combine("old", "agent-20261101.log"), "no");
        var handler = new LogFileListHandler(new LogFolderReader(_folder.PathOf("agent-.log")));

        var reply = handler.Handle();

        var files = FilesOf(Assert.Single(reply.Payloads));
        Assert.Equal(
            ["agent-20261117.log.gz", "agent-20261118.log", "agent-20261119.log"],
            files.Select(file => file.Name).Order(StringComparer.Ordinal));
        Assert.Equal(new FileInfo(_folder.PathOf("agent-20261119.log")).Length, files.Single(file => file.Name == "agent-20261119.log").Size);
        Assert.Equal(2, files.Single(file => file.Name == "agent-20261117.log.gz").Size);
    }

    // Scenario: PORTAL-003/S-29 목록은 고친 시각이 늦은 파일이 먼저이고 시각이 같으면 이름의 거꾸로이며 시각은 초 아래를 버린 UTC이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-29")]
    public void Handle_FilesWithTimes_OrdersByTimeThenReversedNameAndFormatsUtc()
    {
        var folder = new FakeLogFolder();
        var tie = new DateTimeOffset(2026, 11, 19, 10, 2, 3, 987, TimeSpan.FromHours(9));
        folder.Put("agent-20261118.log", "a", new DateTimeOffset(2026, 11, 18, 23, 59, 59, 900, TimeSpan.FromHours(9)));
        folder.Put("agent-20261119.log", "b", tie);
        folder.Put("agent-20261117.log.gz", "c", tie);

        var reply = new LogFileListHandler(folder).Handle();

        var files = FilesOf(Assert.Single(reply.Payloads));
        Assert.Equal(["agent-20261119.log", "agent-20261117.log.gz", "agent-20261118.log"], files.Select(file => file.Name));
        Assert.Equal("2026-11-19T01:02:03Z", files[0].Date);
        Assert.Equal("2026-11-18T14:59:59Z", files[2].Date);
    }

    // Scenario: PORTAL-003/S-29 목록은 고친 시각이 늦은 파일이 먼저이고 시각이 같으면 이름의 거꾸로이며 시각은 초 아래를 버린 UTC이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-29")]
    public void Handle_NoLogFiles_IsSuccessWithEmptyList()
    {
        var reply = new LogFileListHandler(new FakeLogFolder()).Handle();

        var payload = Assert.Single(reply.Payloads);
        Assert.Equal((true, string.Empty), LogSamples.Header(payload));
        Assert.Empty(FilesOf(payload));
    }
}
