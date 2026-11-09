using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 중지 요청 뒤에는 주입하지 않는다(BR-59). 계약: <c>InjectionStartup.RunAsync</c>와 <c>NewInjectionPath.InjectAsync</c>는 이미 취소된 토큰을 받으면
/// 준비(제거 신호, 첫 문서, 파이프), 표시 값 증가, 주입 시도를 하지 않고 <see cref="OperationCanceledException"/>으로 끝나거나 조용히 돌아온다.
/// </summary>
public sealed class InjectionCancellationTests
{
    private static async Task RunIgnoringCancellationAsync(Func<Task> action)
    {
        try
        {
            await action().WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (OperationCanceledException)
        {
            // 취소로 끝나도 괜찮다.
        }
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task RunAsync_CancelledBeforeNewInjection_PreparesNothingAndNeverInjects()
    {
        var rig = new StartupRig();
        rig.Port.DllLoaded = false;
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await RunIgnoringCancellationAsync(() => rig.Startup.RunAsync(Documents.A, stop.Token));

        Assert.Equal(0, rig.AttemptCalls);
        Assert.Empty(rig.Path.Marker.Writes);
        Assert.Equal(0, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(0, rig.Order.CountOf("첫 문서 쓰기"));
        Assert.Null(rig.Path.InjectionReason);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task RunAsync_CancelledBeforeReconnect_DoesNotStartPipeServer()
    {
        var rig = new StartupRig();
        rig.Port.DllLoaded = true;
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await RunIgnoringCancellationAsync(() => rig.Startup.RunAsync(Documents.A, stop.Token));

        Assert.Equal(0, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(0, rig.AttemptCalls);
        Assert.Empty(rig.Path.Marker.Writes);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task InjectAsync_CancelledBeforeMarkerCheck_DoesNotIncreaseMarkerOrAttempt()
    {
        var rig = new StartupRig(marker: Fakes.FakeCrashMarkerFile.WithValue(1));
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await RunIgnoringCancellationAsync(() => rig.Path.NewPath.InjectAsync(rig.Path.Request, stop.Token));

        Assert.Equal(0, rig.AttemptCalls);
        Assert.Empty(rig.Path.Marker.Writes);
        Assert.Equal(1, rig.Path.Marker.Value);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task InjectAsync_CancelledAfterFirstFailedAttempt_DoesNotTryAgain()
    {
        var rig = new StartupRig(attempt: Fakes.FakeInjectionAttempt.FailingAt("대상 열기", "대상 열기", "대상 열기"));
        using var stop = new CancellationTokenSource();
        var injecting = rig.Path.NewPath.InjectAsync(rig.Path.Request, stop.Token);

        await stop.CancelAsync();
        await RunIgnoringCancellationAsync(() => injecting);

        Assert.Equal(1, rig.AttemptCalls);
        Assert.Null(rig.Path.InjectionReason);
    }
}
