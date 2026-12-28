using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 주입 뒤 대기(BR-51~53). 계약: <c>ProtectionWaiter</c>(Core.Startup)는 <c>Task WaitForProtectionAddedAsync(CancellationToken)</c>,
/// <c>Task&lt;bool&gt; WaitForConnectionAsync(CancellationToken)</c>, <c>OnConnectionChanged(bool)</c>, <c>OnProtectionAdded()</c>,
/// <c>OnProtectionRemoved(string reason)</c>를 가진다. 대기 시간은 모두 30초(<c>PathServices.Clock</c>)이고, 주입 사유 자리를 직접 켜고 지운다.
/// <c>ReconnectPath.RunAsync(CancellationToken)</c>는 <c>Task&lt;bool&gt;</c>(30초 안에 연결되면 true)를 돌려준다.
/// </summary>
public sealed class ProtectionWaiterTests
{
    private const string TimeoutReason = PathRig.InjectionPrefix + "protection_added 시간 초과 (30초)";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static PathRig NewRig() => new(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());

    [Fact]
    public void WaitForProtectionAdded_ReleasedBeforeWaiting_KeepsTheRealReason()
    {
        var rig = NewRig();
        rig.Waiter.BeginAttempt();
        rig.Waiter.OnProtectionRemoved("후킹을 시작하지 못했습니다");

        var waiting = rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None);

        Assert.True(waiting.IsCompletedSuccessfully);
        Assert.Equal(PathRig.InjectionPrefix + "DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다)", rig.InjectionReason);
        // 다음 시도는 이전 DLL의 보고에 속지 않고 다시 기다린다.
        rig.Waiter.BeginAttempt();
        Assert.False(rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None).IsCompleted);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public async Task WaitForProtectionAdded_AddedWithin30Seconds_EndsWithoutReason()
    {
        var rig = NewRig();
        var waiting = rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None);

        rig.Clock.Advance(TimeSpan.FromSeconds(20));
        rig.Waiter.OnProtectionAdded();

        await waiting.WaitAsync(Limit);
        Assert.Null(rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public async Task WaitForProtectionAdded_OnlyPipeConnectedFor30Seconds_SetsTimeoutReason()
    {
        var rig = NewRig();
        var waiting = rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None);

        rig.Waiter.OnConnectionChanged(true);
        rig.Clock.Advance(TimeSpan.FromSeconds(30));

        await waiting.WaitAsync(Limit);
        Assert.Equal(TimeoutReason, rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public async Task OnProtectionAdded_ArrivesAfterTimeout_ClearsReason()
    {
        var rig = NewRig();
        var waiting = rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None);
        rig.Clock.Advance(TimeSpan.FromSeconds(30));
        await waiting.WaitAsync(Limit);
        Assert.Equal(TimeoutReason, rig.InjectionReason);

        rig.Waiter.OnProtectionAdded();

        Assert.Null(rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public async Task OnProtectionRemoved_DuringWait_SetsReleasedReasonAndEndsWait()
    {
        var rig = NewRig();
        var waiting = rig.Waiter.WaitForProtectionAddedAsync(CancellationToken.None);

        rig.Waiter.OnProtectionRemoved("함수 위치 없음");

        await waiting.WaitAsync(Limit);
        Assert.Equal(PathRig.InjectionPrefix + "DLL이 보호를 해제했습니다 (함수 위치 없음)", rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-54 재연결은 30초가 지나도 fail이 아니고 다시 넣지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-54")]
    public async Task ReconnectRunAsync_NoConnectionFor30Seconds_WarnsWithoutReasonAndStopsWaiting()
    {
        var rig = NewRig();
        var reconnecting = rig.Reconnect.RunAsync(CancellationToken.None);

        rig.Clock.Advance(TimeSpan.FromSeconds(30));

        var connected = await reconnecting.WaitAsync(Limit);
        Assert.False(connected);
        Assert.Contains("LDAP DLL이 30초 안에 다시 연결되지 않았습니다. 배경에서 계속 기다립니다", rig.Log.Warnings);
        Assert.Empty(rig.Reasons.Current);
        Assert.Equal(0, rig.Attempt.Calls);
    }

    // Scenario: LDAP-002/S-54 재연결은 30초가 지나도 fail이 아니고 다시 넣지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-54")]
    public async Task ReconnectRunAsync_ConnectedWithin30Seconds_LogsReconnected()
    {
        var rig = NewRig();
        var reconnecting = rig.Reconnect.RunAsync(CancellationToken.None);

        rig.Clock.Advance(TimeSpan.FromSeconds(3));
        rig.Waiter.OnConnectionChanged(true);

        var connected = await reconnecting.WaitAsync(Limit);
        Assert.True(connected);
        Assert.Contains("LDAP DLL이 다시 연결되었습니다", rig.Log.Infos);
        Assert.Empty(rig.Log.Warnings);
    }
}
