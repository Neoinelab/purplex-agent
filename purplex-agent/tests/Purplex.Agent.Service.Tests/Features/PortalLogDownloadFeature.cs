using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 로그 파일을 1.5MB 조각으로 나눠 보내고 로그 폴더 밖은 읽지 않는다(PORTAL-003 BR-35~BR-42).</summary>
public sealed class PortalLogDownloadFeature
{
    private const string Download = "log_file_download";

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    // Scenario: PORTAL-003/S-36 3MB 로그 파일은 조각 메시지 두 개로 차례대로 나간다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-36")]
    public async Task LogFileDownload_ThreeMegabyteFile_SendsTwoChunksInOrder()
    {
        // Given
        using var rig = new LogRig();
        var content = RandomBytes(3145728);
        rig.WriteBytes("agent-20261118.log", content);
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest("agent-20261118.log"));
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.SentOfType(Download).Length >= 2));
        Thread.Sleep(100);
        var chunks = rig.SentOfType(Download);
        Assert.Equal(2, chunks.Length);
        var first = PortalProbe.Payload(chunks[0]);
        Assert.Equal(LogSamples.OrderedKeys, LogSamples.Keys(first));
        Assert.Equal("""{"success":true,"message":""}""", first.GetProperty("header").GetRawText());
        Assert.Equal([0, 1], chunks.Select(text => PortalProbe.Payload(text).GetProperty("chunkIndex").GetInt32()));
        Assert.All(chunks, text => Assert.Equal(2, PortalProbe.Payload(text).GetProperty("totalChunks").GetInt32()));
        Assert.Equal(content, LogSamples.Joined(rig.ChunkPayloads()));
        Assert.True(rig.WaitForInfo("로그 파일을 보냅니다: agent-20261118.log (3145728바이트, 조각 2개)"));
    }

    // Scenario: PORTAL-003/S-37 없는 로그 파일은 R9로 실패 응답한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-37")]
    public async Task LogFileDownload_MissingFile_RespondsWithR9AndWarns()
    {
        // Given
        using var rig = new LogRig();
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest("agent-20261101.log"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal(
            """{"header":{"success":false,"message":"File not found: agent-20261101.log"},"chunkIndex":0,"totalChunks":0}""",
            PortalProbe.Payload(rig.Sent[1]).GetRawText());
        Assert.True(rig.WaitForWarning("로그 파일 내려받기 요청을 거부했습니다: File not found: agent-20261101.log"));
    }

    // Scenario: PORTAL-003/S-38 로그 폴더 밖의 실제 파일을 가리키는 이름은 거부하고 조각을 하나도 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-38")]
    public async Task LogFileDownload_NamePointingOutsideFolder_RejectsAndSendsNoChunk()
    {
        // Given
        using var rig = new LogRig();
        rig.Folder.Write("appsettings.json", """{"secret":"outside"}""");
        rig.Folder.Write(Path.Combine("logs2", "agent-20261119.log"), "neighbour\r\n");
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest("../appsettings.json"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal(LogRig.Fixture("log-file-download-error.agent.json"), rig.Sent[1]);
        rig.Send(LogSamples.DownloadRequest(@"..\logs2\agent-20261119.log"));
        Assert.True(rig.WaitForSent(3));
        Assert.Equal((false, @"Invalid path: ..\logs2\agent-20261119.log"), LogSamples.Header(PortalProbe.Payload(rig.Sent[2]).GetRawText()));
        Assert.DoesNotContain(rig.Sent, text => text.Contains("chunkData", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-003/S-40 조각을 보내는 동안 파일에 더해진 줄은 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-40")]
    public async Task LogFileDownload_FileGrowsWhileSending_SendsBytesOfTheRequestMoment()
    {
        // Given
        using var rig = new LogRig();
        var content = RandomBytes(2000000);
        rig.WriteBytes("agent-20261119.log", content);
        rig.Hooks.BeforeSend = (text, _) =>
        {
            if (LogRig.ChunkIndexOf(text) == 0)
            {
                rig.AppendLog("agent-20261119.log", new byte[1000]);
            }

            return Task.CompletedTask;
        };
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest("agent-20261119.log"));
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.SentOfType(Download).Length >= 2));
        Thread.Sleep(100);
        var chunks = rig.ChunkPayloads();
        Assert.Equal(2, LogSamples.Parse(chunks[0]).GetProperty("totalChunks").GetInt32());
        Assert.Equal(content, LogSamples.Joined(chunks));
    }
}
