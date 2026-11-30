using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 로그 폴더의 로그 파일 목록을 돌려준다(PORTAL-003 BR-31~BR-34).</summary>
public sealed class PortalLogFileListFeature
{
    // Scenario: PORTAL-003/S-30 로그 폴더가 없으면 R6으로 실패 응답한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-30")]
    public async Task LogFileList_FolderDeleted_RespondsWithR6()
    {
        // Given
        using var rig = new LogRig();
        Directory.Delete(rig.LogDirectory, recursive: true);
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.Request("log_file_list"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal("""{"header":{"success":false,"message":"Log directory not found"},"files":[]}""", PortalProbe.Payload(rig.Sent[1]).GetRawText());
    }

    // Scenario: PORTAL-003/S-31 목록 응답은 예시 파일과 같은 모양이고 L309를 남긴다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-31")]
    public async Task LogFileList_TwoFiles_EqualsFixtureAndLogsCount()
    {
        // Given
        using var rig = new LogRig();
        var today = rig.WriteBytes("agent-20261119.log", new byte[2048]);
        var packed = rig.WriteBytes("agent-20261112.log.gz", new byte[512]);
        File.SetLastWriteTimeUtc(today, new DateTime(2026, 11, 19, 1, 2, 3, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(packed, new DateTime(2026, 11, 12, 15, 0, 0, DateTimeKind.Utc));
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.Request("log_file_list"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal(LogRig.Fixture("log-file-list.agent.json"), rig.Sent[1]);
        Assert.True(rig.WaitForInfo("로그 파일 목록을 보냈습니다: 2개"));
    }
}
