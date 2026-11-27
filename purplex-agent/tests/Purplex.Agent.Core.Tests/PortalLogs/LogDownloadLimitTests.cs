using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>내려받기로 보낼 바이트의 상한 10MB(PORTAL-003 BR-37, BR-38). 임시 폴더의 실제 파일을 읽는다.</summary>
public sealed class LogDownloadLimitTests : IDisposable
{
    private const int Limit = 10485760;
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private PortalLogReply Download(string fileName, byte[] bytes)
    {
        Directory.CreateDirectory(_folder.Root);
        File.WriteAllBytes(_folder.PathOf(fileName), bytes);
        var pattern = LogFileNamePattern.From(_folder.PathOf("agent-.log"));
        var handler = new LogFileDownloadHandler(new LogFolderReader(_folder.PathOf("agent-.log")), pattern);
        return handler.Handle(LogSamples.Content(LogSamples.DownloadRequest(fileName)));
    }

    // Scenario: PORTAL-003/S-39 보낼 바이트는 많아야 10MB이고 큰 압축 파일은 거부한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-39")]
    [InlineData("agent-20261118.log", Limit)]
    [InlineData("agent-20261117.log.gz", Limit)]
    public void Handle_FileWithinLimit_SendsWholeFile(string fileName, int size)
    {
        var bytes = LogSamples.Pattern(size);

        var reply = Download(fileName, bytes);

        Assert.Equal(7, reply.Payloads.Count);
        Assert.Equal(bytes, LogSamples.Joined(reply.Payloads));
    }

    // Scenario: PORTAL-003/S-39 보낼 바이트는 많아야 10MB이고 큰 압축 파일은 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-39")]
    public void Handle_LogFileOverLimit_SendsOnlyLastTenMegabytesWithEmptyMessage()
    {
        var bytes = LogSamples.Pattern(12000000);

        var reply = Download("agent-20261118.log", bytes);

        Assert.Equal(7, reply.Payloads.Count);
        Assert.All(reply.Payloads, payload => Assert.Equal((true, string.Empty), LogSamples.Header(payload)));
        Assert.Equal(bytes[1514240..], LogSamples.Joined(reply.Payloads));
    }

    // Scenario: PORTAL-003/S-39 보낼 바이트는 많아야 10MB이고 큰 압축 파일은 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-39")]
    public void Handle_CompressedFileOverLimit_RejectsWithR11()
    {
        var reply = Download("agent-20261117.log.gz", new byte[Limit + 1]);

        var payload = Assert.Single(reply.Payloads);
        var parsed = LogSamples.Parse(payload);
        Assert.Equal(
            (false, "File too large: agent-20261117.log.gz (10485761 bytes, limit 10485760)"),
            LogSamples.Header(payload));
        Assert.Equal(["header", "chunkIndex", "totalChunks"], LogSamples.Keys(parsed));
        Assert.Equal(0, parsed.GetProperty("totalChunks").GetInt32());
    }
}
