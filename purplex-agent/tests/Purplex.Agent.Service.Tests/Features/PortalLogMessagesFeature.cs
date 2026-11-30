using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 로그 메시지 다섯 가지는 처리가 붙어 응답하고, 에이전트만 보내는 log_runtime_appended는 모르는 메시지로 다룬다(PORTAL-003 BR-1, BR-3).</summary>
public sealed class PortalLogMessagesFeature
{
    // Scenario: PORTAL-003/S-45 포털이 보낸 log_runtime_appended는 모르는 메시지로 무시한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-45")]
    public async Task Receive_LogRuntimeAppendedFromPortal_IsUnknownAndKeepsConnection()
    {
        // Given
        using var rig = new LogRig();
        await rig.StartConnectedAsync();
        // When
        rig.Send("""{"messageType":"log_runtime_appended","data":{"lines":["x"]}}""");
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Rig.Log.CountOf("WRN", "알 수 없는 포털 메시지를 무시합니다: log_runtime_appended") == 1));
        Thread.Sleep(100);
        Assert.Single(rig.Sent);
        Assert.Single(rig.Rig.Portal.Connections);
        Assert.False(rig.Rig.Portal.Latest!.IsDisposed);
    }

    // Scenario: PORTAL-003/S-46 처리가 붙은 로그 메시지에는 아직 처리하지 않는다는 경고가 남지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-46")]
    [InlineData("log-level-change.portal.json", "log_level_change")]
    [InlineData("log-runtime.portal.json", "log_runtime")]
    [InlineData("log-runtime-stop.portal.json", "log_runtime_stop")]
    [InlineData("log-file-list.portal.json", "log_file_list")]
    [InlineData("log-file-download.portal.json", "log_file_download")]
    public async Task Receive_HandledLogMessage_AnswersWithoutNotYetHandledWarning(string requestFile, string messageType)
    {
        // Given
        using var rig = new LogRig();
        rig.WriteLog("agent-20261119.log", "line-1\r\n");
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogRig.Fixture(requestFile));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal(messageType, PortalProbe.Type(rig.Sent[1]));
        Assert.DoesNotContain(rig.Rig.Log.Warnings, text => text.StartsWith("아직 처리하지 않는 포털 메시지를 무시합니다", StringComparison.Ordinal));
    }
}
