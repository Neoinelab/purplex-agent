using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 시작 경로는 감시 시작 실패에도 멈추지 않고(BR-26), 중지 요청 뒤에는 주입하지 않는다(BR-59).
/// 리뷰 확정 지적 1·2를 먼저 잡는 시험이다. 기존 조립 위에 Fake 포트만 바꿔 끼운다(<see cref="ProtectionHostRig"/>).
/// </summary>
public sealed class LdapStartPathRobustnessFeature
{
    // Scenario: LDAP-002/S-55 시작 경로가 BR-56의 순서로 돈다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-55")]
    public void Runner_WatchStartFails_WarnsAndStillSelectsPreparesAndInjects()
    {
        // Given
        using var rig = new ProtectionHostRig();
        rig.Watcher.Failure = "감시 실패 흉내";
        // When
        rig.Finish(rig.Runner.RunAsync(CancellationToken.None));
        // Then
        Assert.Contains("규칙 파일 감시를 시작하지 못했습니다: 감시 실패 흉내", rig.Log.Warnings);
        Assert.Empty(rig.Log.Errors);
        Assert.Equal(1, rig.Order.CountOf("규칙 파일 읽기"));
        Assert.Equal(1, rig.Order.CountOf("제거 신호 끄기"));
        Assert.Equal(1, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(1, rig.Attempt.Calls);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task Runner_StopDuringOffsetsCalculation_DoesNotPrepareWriteMarkerOrInject()
    {
        // Given
        using var rig = new ProtectionHostRig();
        using var release = new ManualResetEventSlim();
        rig.Offsets.Block = release;
        using var stop = new CancellationTokenSource();
        var run = Task.Run(() => rig.Runner.RunAsync(stop.Token), CancellationToken.None);
        Assert.True(rig.WaitUntilCalled("함수 위치 계산"));
        // When
        await stop.CancelAsync();
        release.Set();
        await FinishIgnoringCancellationAsync(run);
        // Then
        Assert.Equal(0, rig.Attempt.Calls);
        Assert.Equal(0, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(0, rig.Order.CountOf("후보 프로세스 읽기"));
        Assert.Empty(rig.Marker.Writes);
        Assert.Null(rig.Marker.Value);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task Runner_StopDuringOffsetsCalculationWithDllPresent_DoesNotStartPipeEither()
    {
        // Given
        using var rig = new ProtectionHostRig();
        rig.Port.DllLoaded = true;
        using var release = new ManualResetEventSlim();
        rig.Offsets.Block = release;
        using var stop = new CancellationTokenSource();
        var run = Task.Run(() => rig.Runner.RunAsync(stop.Token), CancellationToken.None);
        Assert.True(rig.WaitUntilCalled("함수 위치 계산"));
        // When
        await stop.CancelAsync();
        release.Set();
        await FinishIgnoringCancellationAsync(run);
        // Then
        Assert.Equal(0, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(0, rig.Attempt.Calls);
        Assert.Empty(rig.Marker.Writes);
    }

    private static async Task FinishIgnoringCancellationAsync(Task run)
    {
        try
        {
            await run.WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (OperationCanceledException)
        {
            // 취소로 끝나도 괜찮다. 중요한 것은 그 뒤에 아무것도 시작하지 않았다는 점이다.
        }
    }
}
