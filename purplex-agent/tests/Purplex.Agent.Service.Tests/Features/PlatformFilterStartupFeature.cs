using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: opnum 판별 실패는 "받지 않음"과 다르게 다뤄 이전 필터를 두고 다음에 다시 판별한다(BR-17). 서비스 시작은 시작 때 처리를 기다리지 않는다(BR-23).
/// 계약: <c>PlatformFilterService.StartupCompleted</c>(Task)는 시작 때 처리가 끝나면 완료되고, 처리하지 않는 경우(안전 잠금 거절 등)에는 이미 완료되어 있다.
/// </summary>
public sealed class PlatformFilterStartupFeature : IDisposable
{
    private readonly PlatformFilterRig _rig = new();

    public void Dispose() => _rig.Dispose();

    // Scenario: RPC-005/S-61 opnum 판별이 "받지 않음"이 아닌 오류로 실패하면 이전 필터를 두고 다음에 다시 판별한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-61")]
    public async Task ProbeFails_KeepsPreviousFiltersAndProbesAgainOnNextSave()
    {
        // Given
        const string failure = "0x80070005";
        _rig.WithB3Installed();
        _rig.Engine.FailAt(PlatformFilterStep.OpnumProbe, 0x80070005);
        _rig.WriteFile(PlatformFilterFiles.EfsOnly);
        // When
        await _rig.StartAsync();
        // Then
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Contains(ApplyFailed("opnum 판별", failure), _rig.Log.Errors);
        Assert.Equal(ReasonApplyFailed(failure), _rig.PlatformReason);
        Assert.Equal(1, _rig.Engine.ProbeCalls);
        // 판별 실패를 풀고 같은 내용을 다시 저장하면 판별을 다시 하고 적용한다.
        _rig.Save(PlatformFilterFiles.EfsOnly);
        _rig.Settle();
        Assert.Equal(2, _rig.Engine.ProbeCalls);
        Assert.Equal(PlatformFilterFiles.EfsOnlyLine, Assert.Single(_rig.Engine.OwnLines, line => !line.StartsWith("audit ", StringComparison.Ordinal)));
        Assert.Null(_rig.PlatformReason);
    }

    // Scenario: RPC-005/S-62 시작 때 처리가 끝나지 않아도 서비스 시작은 끝난다
    [Fact]
    [Trait("Scenario", "RPC-005/S-62")]
    public async Task StartAsync_CommitHeld_ReturnsBeforeCommitIsReleased()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        _rig.Engine.HoldNextCommit();
        // When
        var start = _rig.BeginStartAsync();
        await start.WaitAsync(TimeSpan.FromSeconds(5));
        // Then
        Assert.True(_rig.Engine.WaitUntilCommitHeld(TimeSpan.FromSeconds(10)));
        Assert.False(_rig.Service.StartupCompleted.IsCompleted);
        _rig.Engine.ReleaseCommit();
        await _rig.Service.StartupCompleted.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
    }
}
