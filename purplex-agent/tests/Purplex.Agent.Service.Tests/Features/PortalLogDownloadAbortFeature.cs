using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 조각을 보내다 연결이 끊기거나 서비스가 멈추면 남은 조각을 보내지 않고, 조각 사이에 다른 메시지가 끼어도 순서는 유지된다(PORTAL-003 BR-40, BR-43).</summary>
public sealed class PortalLogDownloadAbortFeature
{
    private const string Download = "log_file_download";
    private const string File18 = "agent-20261118.log";

    private static byte[] Filled(int length)
    {
        var bytes = new byte[length];
        new Random(11).NextBytes(bytes);
        return bytes;
    }

    private static int[] ChunkIndexes(IEnumerable<string> sent) =>
        [.. sent.Select(LogRig.ChunkIndexOf).Where(index => index >= 0)];

    // Scenario: PORTAL-003/S-41 조각을 보내는 중에 끊기거나 멈추면 남은 조각을 보내지 않고 다시 보내지도 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-41")]
    public async Task LogFileDownload_ConnectionClosedAtThirdChunk_StopsAndNeverResumes()
    {
        // Given
        using var rig = new LogRig();
        rig.WriteBytes(File18, Filled(10485760));
        MemoryPortalConnection? connection = null;
        rig.Hooks.BeforeSend = (text, token) =>
        {
            return LogRig.ChunkIndexOf(text) switch
            {
                2 => Task.Run(() => connection!.InjectClose(1000), token),
                >= 3 => Task.Delay(Timeout.Infinite, token),
                _ => Task.CompletedTask,
            };
        };
        await rig.StartConnectedAsync();
        connection = rig.Rig.Portal.Latest;
        // When
        rig.Send(LogSamples.DownloadRequest(File18));
        // Then
        var warning = $"로그 파일 보내기를 멈췄습니다: {File18} (조각 3/7개 보냄, 포털 연결 끊김)";
        Assert.True(rig.WaitForWarning(warning));
        Assert.Equal([0, 1, 2], ChunkIndexes(connection!.Sent));
        rig.AdvanceSeconds(1);
        Assert.True(rig.Rig.WaitForConnection(2));
        rig.AdvanceSeconds(5);
        Assert.Empty(ChunkIndexes(rig.Rig.Portal.Connections[1].Sent));
    }

    // Scenario: PORTAL-003/S-41 조각을 보내는 중에 끊기거나 멈추면 남은 조각을 보내지 않고 다시 보내지도 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-41")]
    public async Task LogFileDownload_ServiceStopsAtThirdChunk_StopsAndLogsStopCause()
    {
        // Given
        using var rig = new LogRig();
        rig.WriteBytes(File18, Filled(10485760));
        var stopping = new List<Task>();
        rig.Hooks.BeforeSend = (text, token) =>
        {
            switch (LogRig.ChunkIndexOf(text))
            {
                case 2:
                    stopping.Add(Task.Run(rig.Rig.BeginStop, token));
                    return Task.CompletedTask;
                case >= 3:
                    return Task.Delay(Timeout.Infinite, token);
                default:
                    return Task.CompletedTask;
            }
        };
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest(File18));
        // Then
        var warning = $"로그 파일 보내기를 멈췄습니다: {File18} (조각 3/7개 보냄, 서비스 멈춤)";
        Assert.True(rig.WaitForWarning(warning));
        Assert.True(PortalRig.WaitUntil(() => stopping.Count == 1));
        rig.Rig.Host.FinishStop(stopping[0]);
        Assert.Equal([0, 1, 2], ChunkIndexes(rig.Rig.Portal.Connections[0].Sent));
    }

    // Scenario: PORTAL-003/S-42 조각 사이에 heartbeat가 끼어 나가도 조각 순서는 유지된다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-42")]
    public async Task LogFileDownload_SlowChunks_KeepsOrderWithHeartbeatBetweenThem()
    {
        // Given
        using var rig = new LogRig();
        rig.WriteBytes(File18, Filled(4718592));
        rig.Hooks.BeforeSend = (text, token) =>
            LogRig.ChunkIndexOf(text) >= 0 ? Task.Delay(TimeSpan.FromSeconds(31), rig.Rig.Clock, token) : Task.CompletedTask;
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.DownloadRequest(File18));
        for (var chunk = 0; chunk < 3; chunk++)
        {
            Assert.True(PortalRig.WaitUntil(() => rig.Rig.Clock.HasTimerDueIn(TimeSpan.FromSeconds(31))), "조각 보내기 대기가 가짜 시계에 등록되지 않았습니다");
            for (var second = 0; second < 6; second++)
            {
                rig.AdvanceSeconds(5);
            }

            rig.AdvanceSeconds(1);
        }

        Assert.True(PortalRig.WaitUntil(() => ChunkIndexes(rig.Sent).Length >= 3));

        // Then
        var sent = rig.Sent;
        Assert.Equal([0, 1, 2], ChunkIndexes(sent));
        Assert.All(rig.SentOfType(Download), text => Assert.Equal(3, PortalProbe.Payload(text).GetProperty("totalChunks").GetInt32()));
        var positions = sent.Select((text, index) => (text, index)).ToList();
        var firstChunk = positions.First(item => LogRig.ChunkIndexOf(item.text) == 0).index;
        var lastChunk = positions.First(item => LogRig.ChunkIndexOf(item.text) == 2).index;
        Assert.Contains(positions, item => item.index > firstChunk && item.index < lastChunk && PortalProbe.Type(item.text) == "heartbeat");
        Assert.False(rig.Hooks.Overlapped);
        Assert.False(rig.Rig.Portal.Latest!.Overlapped);
    }
}
