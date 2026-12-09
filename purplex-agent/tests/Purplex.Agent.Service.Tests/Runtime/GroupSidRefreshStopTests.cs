using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Runtime;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Service.Tests.Runtime;

/// <summary>다시 조회를 도는 작업이 서비스 멈춤, 겹친 차례, 예외를 어떻게 다루는지(AGT-002 BR-13·BR-22, 5절).</summary>
public sealed class GroupSidRefreshStopTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    // 정기 조회가 계정 조회에서 붙잡힌 상태의 실제 호스트. 풀면 바뀐 SID를 돌려준다.
    private static async Task<(PortalRulesRig Rig, LookupHold Hold)> StartWithLookupHeldAsync()
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        var rig = await GroupSidHost.StartAsync(resolver);
        resolver.Found(Helpdesk, NewSid);
        var hold = resolver.HoldNext(ScriptedSidResolver.Resolved(NewSid));
        rig.PassRefreshInterval();
        await hold.Entered.WaitAsync(Patience);
        return (rig, hold);
    }

    // Scenario: AGT-002/S-30 멈추기 시작한 뒤에 끝난 조회는 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-30")]
    public async Task Stop_LookupEndsWhileStopWaits_WritesNothing()
    {
        var (rig, hold) = await StartWithLookupHeldAsync();
        using var owned = rig;
        var stopping = rig.Get<ProtectionWorkers>().StopAsync();

        hold.Release();
        await stopping.WaitAsync(Patience);
        // 두 번째 호출은 진행 중이던 조회 작업이 끝날 때까지 기다린다.
        await rig.Get<GroupSidRefreshWork>().StopAsync().WaitAsync(Patience);

        Assert.Single(rig.Ldap.Writes);
    }

    // Scenario: AGT-002/S-30 멈추기 시작한 뒤에 끝난 조회는 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-30")]
    public async Task Stop_LookupOutlastsStopWait_FinishesStoppingAndWritesNothingLater()
    {
        var (rig, hold) = await StartWithLookupHeldAsync();
        using var owned = rig;
        var stopping = rig.Get<ProtectionWorkers>().StopAsync();
        // 5초 기다림이 끝나게 한다. 조회는 아직 붙잡혀 있다.
        Assert.True(PortalRig.WaitUntil(() =>
        {
            rig.Advance(1);
            return stopping.IsCompleted;
        }), "조회가 끝나지 않으면 멈춤도 끝나지 않습니다");
        await stopping;

        hold.Release();
        await rig.Get<GroupSidRefreshWork>().StopAsync().WaitAsync(Patience);

        Assert.Single(rig.Ldap.Writes);
    }

    // Scenario: AGT-002/S-30 멈추기 시작한 뒤에 끝난 조회는 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-30")]
    public async Task StartIfIdle_AfterStop_StartsNoLookup()
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        var work = rig.Get<GroupSidRefreshWork>();
        await work.StopAsync().WaitAsync(Patience);
        var lookups = resolver.CountOf(Helpdesk);

        rig.PassRefreshInterval();
        work.StartIfIdle();

        // 새 작업이 생겼다면 이 사이에 조회한다.
        Thread.Sleep(300);
        Assert.Equal(lookups, resolver.CountOf(Helpdesk));
    }

    // Scenario: AGT-002/S-26 앞의 조회가 끝나지 않았으면 이번 차례를 건너뛴다
    [Fact]
    [Trait("Scenario", "AGT-002/S-26")]
    public async Task Stop_AfterAnotherTickDuringLookup_StillWaitsForThatLookup()
    {
        var (rig, hold) = await StartWithLookupHeldAsync();
        using var owned = rig;
        var work = rig.Get<GroupSidRefreshWork>();

        work.StartIfIdle();
        var stopping = work.StopAsync();

        // 겹쳐 띄운 작업이 앞 작업을 가리면 멈춤이 바로 끝나 버린다.
        Thread.Sleep(300);
        Assert.False(stopping.IsCompleted);
        hold.Release();
        await stopping.WaitAsync(Patience);
    }

    // Scenario: AGT-002/S-27 이름의 제어 문자는 로그와 상태에 그대로 남기지 않는다
    // 같은 비밀 규칙(5절)의 예외 쪽이다. 예외 메시지는 남기지 않고 형식 이름만 남긴다.
    [Fact]
    [Trait("Scenario", "AGT-002/S-27")]
    public async Task Refresh_LookupThrows_LogsTypeNameOnlyAndKeepsRunning()
    {
        const string Secret = "CORP\\svc-secret 계정의 암호";
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        resolver.ThrowNext(new InvalidOperationException(Secret));

        rig.PassRefreshInterval();

        Assert.True(
            PortalRig.WaitUntil(() => rig.Portal.Log.Errors.Any(line => line.Contains(nameof(InvalidOperationException), StringComparison.Ordinal))),
            "예외가 로그에 남지 않았습니다");
        Assert.True(rig.Portal.Log.NeverMentions(Secret));
        // 한 번의 예외 뒤에도 다음 정기 조회는 돌고 바뀐 SID를 보낸다.
        resolver.Found(Helpdesk, NewSid);
        rig.PassRefreshInterval();
        rig.WaitForWrites(2);
    }
}
