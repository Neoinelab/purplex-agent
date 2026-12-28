using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>LDAP DLL이 스스로 빠진 뒤의 다시 주입: 간격, 횟수 제한, 주입하면 안 되는 경우(PRD D-32).</summary>
public sealed class LdapReinjectionTests : IDisposable
{
    private const string AttachFailed = "후킹을 시작하지 못했습니다";

    private readonly CancellationTokenSource _stop = new();
    private readonly StartupRig _rig;
    private readonly Task _watch;

    public LdapReinjectionTests()
        : this(new FakeInjectionAttempt())
    {
    }

    private LdapReinjectionTests(FakeInjectionAttempt attempt)
    {
        _rig = new StartupRig(attempt);
        var ports = new ReinjectionPorts(_rig.Routes, _rig.Path.NewPath, _rig.Unload);
        var reinjection = new LdapReinjection(ports, _rig.Path.Waiter, _rig.Path.Services);
        _watch = reinjection.RunAsync(_stop.Token);
    }

    public void Dispose()
    {
        _stop.Cancel();
        Assert.True(_watch.Wait(TimeSpan.FromSeconds(10)), "멈췄는데 지켜보기가 끝나지 않았습니다");
        _stop.Dispose();
    }

    [Fact]
    public void Release_HookStartFailed_InjectsAgainAfterOneMinute()
    {
        Release(AttachFailed);

        WaitForDelay(1);
        _rig.Path.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(0, _rig.AttemptCalls);
        _rig.Path.Clock.Advance(TimeSpan.FromSeconds(1));

        WaitForAttempts(1);
        _rig.Path.Waiter.OnProtectionAdded();
        Assert.Null(_rig.Path.InjectionReason);
        // 처음 주입과 같은 경로라 크래시 방지 표시도 남긴다.
        Assert.Single(_rig.Path.Marker.Writes);
    }

    [Fact]
    public void Release_KeepsHappening_StopsAfterThreeReinjections()
    {
        foreach (var (minutes, attempt) in new[] { (1, 1), (5, 2), (15, 3) })
        {
            Release(AttachFailed);
            PassDelay(minutes);
            WaitForAttempts(attempt);
        }

        Release(AttachFailed);

        WaitForLog("다시 주입을 3번 시도했지만");
        _rig.Path.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(3, _rig.AttemptCalls);
        Assert.Equal(PathRig.InjectionPrefix + $"DLL이 보호를 해제했습니다 ({AttachFailed})", _rig.Path.InjectionReason);
    }

    [Fact]
    public void Release_EveryInjectionFails_UsesAllThreeTurns()
    {
        // LSASS에 DLL이 없으면 해제 보고가 다시 오지 않는다. 그래도 5분·15분 차례가 와야 한다.
        using var test = new LdapReinjectionTests(FakeInjectionAttempt.FailingAt("시도 첫 단계 읽기"));

        test.Release(AttachFailed);
        test.PassFailedTurn(1, attempts: 3);
        test.PassFailedTurn(5, attempts: 6);
        test.PassFailedTurn(15, attempts: 9);

        test.WaitForLog("다시 주입을 3번 시도했지만");
    }

    [Fact]
    public void Release_TargetBlockedOnce_TriesAgainNextTurn()
    {
        _rig.Port.Processes = [];
        Release(AttachFailed);
        PassDelay(1);
        WaitForDelay(5);
        Assert.Equal(0, _rig.AttemptCalls);

        _rig.Port.Processes = [new ProcessInfo(1234, @"C:\TestSystem\lsass.exe")];
        PassDelay(5);

        WaitForAttempts(1);
    }

    [Fact]
    public void Release_AfterADayOfProtection_StartsCountingAgain()
    {
        Release(AttachFailed);
        PassDelay(1);
        WaitForAttempts(1);
        _rig.Path.Waiter.OnProtectionAdded();
        _rig.Path.Clock.SetUtcNow(_rig.Path.Clock.GetUtcNow() + TimeSpan.FromHours(24));

        Release("DLL 작업 오류");

        PassDelay(1);
        WaitForAttempts(2);
    }

    [Theory]
    [InlineData("Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요")]
    [InlineData("후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다")]
    [InlineData("처음 보는 사유")]
    public void Release_ReasonThatCannotRecover_DoesNotInject(string reason)
    {
        Release(reason);

        WaitForLog("다시 주입해도 되는 해제 사유가 아니어서");
        _rig.Path.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(0, _rig.AttemptCalls);
    }

    [Fact]
    public void Release_LaterReasonCannotRecover_CancelsThePendingReinjection()
    {
        Release("DLL 작업 오류");
        WaitForDelay(1);

        Release("후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다");
        PassDelay(1);

        WaitForLog("다시 주입해도 되는 해제 사유가 아니어서");
        Assert.Equal(0, _rig.AttemptCalls);
    }

    [Fact]
    public void Release_UnloadSignalIsOn_DoesNotInject()
    {
        _rig.Unload.Signaled = true;

        Release("제거 신호 또는 DLL 작업 종료");
        PassDelay(1);

        WaitForLog("제거 신호가 켜져 있어");
        Assert.Equal(0, _rig.AttemptCalls);
    }

    [Fact]
    public void Release_DllStillInLsass_ChecksAgainInsteadOfInjecting()
    {
        _rig.Port.DllLoaded = true;
        Release("DLL 작업 오류");
        PassDelay(1);
        WaitForLog("아직 LSASS에 남아 있어");
        Assert.Equal(0, _rig.AttemptCalls);

        _rig.Port.DllLoaded = false;
        PassDelay(5);

        WaitForAttempts(1);
    }

    [Fact]
    public async Task Release_StopWhileWaiting_DoesNotInject()
    {
        Release(AttachFailed);
        WaitForDelay(1);

        await _stop.CancelAsync();

        await _watch.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, _rig.AttemptCalls);
    }

    [Fact]
    public void AllowsReinjection_SharedSampleFile_AllowsAllButHooksLeft()
    {
        var allowed = ContractSamples.ReadText("ldap-event/release-reasons.fields.tsv").Split('\n')
            .Select(line => line.Split('\t'))
            .Where(cells => LdapReleaseReasons.AllowsReinjection(cells[1]))
            .Select(cells => cells[0]);

        Assert.Equal(["first_document_timeout", "attach_failed", "worker_fault", "finished"], allowed);
    }

    private void Release(string reason) => _rig.Path.Waiter.OnProtectionRemoved(reason);

    private void PassDelay(int minutes)
    {
        WaitForDelay(minutes);
        _rig.Path.Clock.Advance(TimeSpan.FromMinutes(minutes));
    }

    // 차례 하나는 5초 간격으로 3번 시도한다.
    private void PassFailedTurn(int minutes, int attempts)
    {
        PassDelay(minutes);
        for (var round = 0; round < 200 && _rig.AttemptCalls < attempts; round++)
        {
            if (WalRig.WaitUntil(() => _rig.AttemptCalls >= attempts || _rig.Path.Clock.HasTimerDueIn(TimeSpan.FromSeconds(5))) && _rig.AttemptCalls < attempts)
            {
                _rig.Path.Clock.Advance(TimeSpan.FromSeconds(5));
            }
        }

        Assert.Equal(attempts, _rig.AttemptCalls);
    }

    private void WaitForDelay(int minutes) =>
        Assert.True(WalRig.WaitUntil(() => _rig.Path.Clock.HasTimerDueIn(TimeSpan.FromMinutes(minutes))), $"{minutes}분 뒤의 다시 주입을 예약하지 않았습니다");

    /// <summary>시도 뒤 보호 시작 보고를 기다리기 시작할 때까지 본다. 그 전에 보낸 해제 보고는 30초 대기가 놓친다.</summary>
    private void WaitForAttempts(int count)
    {
        Assert.True(WalRig.WaitUntil(() => _rig.AttemptCalls == count), $"주입 시도가 {count}번이 아닙니다 ({_rig.AttemptCalls}번)");
        Assert.True(WalRig.WaitUntil(() => _rig.Path.Clock.HasTimerDueIn(TimeSpan.FromSeconds(30))), "보호 시작 보고를 기다리지 않습니다");
    }

    private void WaitForLog(string text) =>
        Assert.True(WalRig.WaitUntil(() => _rig.Path.Log.All.Any(entry => entry.Contains(text, StringComparison.Ordinal))), $"로그가 없습니다: {text}");
}
