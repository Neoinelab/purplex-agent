using System.Text;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 로그 기능과 Collector 목록은 토큰을 어디에도 남기지 않는다(PORTAL-003 BR-54).</summary>
public sealed class PortalLogSecretFeature
{
    private static byte[] ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static bool Contains(byte[] bytes, string secret) =>
        bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(secret)) >= 0;

    // Scenario: PORTAL-003/S-58 토큰 T로 로그 기능과 Collector 목록을 모두 돌려도 T는 어디에도 없다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-58")]
    public async Task AllLogFeatures_WithToken_NeverLeakTheToken()
    {
        // Given
        var secret = PortalSamples.TokenText;
        using var rig = new LogRig(new LogRigOptions { FileLogging = true, Collector = CollectorPlan.Status(401) });
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.LevelRequest("DEBUG"));
        Assert.True(rig.WaitForSent(2));
        rig.Send(LogSamples.RuntimeRequest(5000));
        Assert.True(rig.WaitForSent(3));
        rig.Send(LogSamples.Request("log_file_list"));
        Assert.True(rig.WaitForSent(4));
        rig.Send(LogSamples.DownloadRequest(LogRig.TodayName));
        Assert.True(PortalRig.WaitUntil(() => rig.ChunkPayloads().Length >= 1));
        // When
        rig.AdvanceSeconds(10);
        Assert.True(rig.Rig.StopWithoutAdvancing());
        // Then
        var files = Directory.GetFiles(rig.LogDirectory).Select(ReadShared);
        Assert.All(files, bytes => Assert.False(Contains(bytes, secret)));
        var sent = rig.Rig.Portal.Connections.SelectMany(connection => connection.Sent).ToList();
        Assert.All(sent, text => Assert.DoesNotContain(secret, text, StringComparison.Ordinal));
        Assert.False(Contains(LogSamples.Joined(rig.ChunkPayloads()), secret));
        Assert.True(rig.Rig.Log.NeverMentions(secret));
    }
}
