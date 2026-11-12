using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: Rpc 모드 호스트도 내장 필터를 적용하고 파일을 감시한다(RPC-005 BR-31). 호스트 조립(<c>AgentHostFactory</c>)을 거쳐 시작하고
/// OS 경계(필터 엔진, 감사 정책, 파일 감시)만 Fake로 바꾼다(<see cref="StartPathRig"/>).
/// </summary>
public sealed class PlatformFilterHostModeFeature
{
    // Scenario: RPC-005/S-27 Rpc 모드로 시작하면 RPC 안전 잠금을 통과한 뒤 적용하고 파일을 감시한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-27")]
    public async Task Start_RpcMode_AppliesB3ThenFollowsFileChange()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealRules = true });
        WriteFile(rig, PlatformFilterRig.B3Bytes());
        // When
        await rig.StartAsync();
        var service = rig.Host.Services.GetService<PlatformFilterService>();
        Assert.NotNull(service);
        Assert.True(StartPathRig.WaitUntil(() => service.StartupCompleted.IsCompleted));
        var afterStart = rig.PlatformFilters.Engine.OwnLines;
        WriteFile(rig, new System.Text.UTF8Encoding(false).GetBytes(PlatformFilterFiles.EfsOnly));
        rig.PlatformFilters.Watcher.Raise();
        rig.Clock.Advance(TimeSpan.FromMilliseconds(500));
        var processor = rig.Host.Services.GetRequiredService<PlatformFilterChangeProcessor>();
        processor.Poll();
        Assert.True(StartPathRig.WaitUntil(() => !processor.IsProcessing));
        // Then
        Assert.Equal(PlatformFilterRig.B3Lines, afterStart);
        Assert.True(rig.PlatformFilters.Watcher.Started);
        Assert.Equal(PlatformFilterFiles.EfsOnlyLine, Assert.Single(
            rig.PlatformFilters.Engine.OwnLines, line => !line.StartsWith("audit ", StringComparison.Ordinal)));
    }

    private static void WriteFile(StartPathRig rig, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(rig.PlatformFiltersPath)!);
        File.WriteAllBytes(rig.PlatformFiltersPath, bytes);
        File.SetLastWriteTimeUtc(rig.PlatformFiltersPath, PlatformFilterRig.FileTime.UtcDateTime);
    }
}
