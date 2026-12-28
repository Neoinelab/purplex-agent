using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Startup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.RpcInjection;

/// <summary>응답 없는 프로세스가 다른 프로세스의 주입을 막지 않고, 한 프로세스에는 동시에 주입하지 않는지 확인한다.</summary>
public sealed class ConcurrentInjectionTests
{
    [Fact]
    public async Task 응답_없는_프로세스가_있어도_뒤의_프로세스에_주입한다()
    {
        // 준비
        using var attempt = new PidAttempt();
        attempt.Hold(101);
        await using var rig = new RpcJobRig(new RpcJobRigOptions { Attempt = attempt, MaxConcurrentCandidates = 2 });
        rig.Add(101);
        rig.Start();
        Assert.True(attempt.Held.Wait(TimeSpan.FromSeconds(5)));
        // 실행: 101은 아직 끝나지 않았다.
        foreach (var pid in new[] { 102, 103, 104 })
        {
            rig.Add(pid);
            rig.Offer(pid);
        }

        var othersDone = SpinWait.SpinUntil(() => attempt.CountOf(102) + attempt.CountOf(103) + attempt.CountOf(104) == 3, TimeSpan.FromSeconds(5));
        attempt.Release();
        // 확인
        Assert.True(othersDone);
        Assert.Equal(1, attempt.CountOf(101));
    }

    [Fact]
    public async Task 동시에_처리하는_수는_정한_수를_넘지_않는다()
    {
        // 준비: 모든 시도가 풀어 줄 때까지 끝나지 않는다.
        await using var rig = new RpcJobRig(new RpcJobRigOptions { MaxConcurrentCandidates = 3 });
        rig.Attempt.Release.Reset();
        for (var pid = 101; pid <= 108; pid++)
        {
            rig.Add(pid);
        }

        // 실행
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 3);
        var exceeded = SpinWait.SpinUntil(() => rig.Attempt.Requests.Length > 3, TimeSpan.FromMilliseconds(300));
        var waiting = rig.Job.PendingCount;
        rig.Attempt.Release.Set();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 8 && rig.Job.PendingCount == 0);
        // 확인
        Assert.False(exceeded);
        Assert.Equal(5, waiting);
        Assert.Equal(8, rig.Attempt.Requests.Select(request => request.ProcessId).Distinct().Count());
        Assert.Equal(8, rig.Job.AttemptedCount);
    }

    [Fact]
    public async Task 처리_중인_프로세스가_다시_발견되면_끝난_뒤에_확인한다()
    {
        // 준비
        using var attempt = new PidAttempt();
        attempt.Hold(101);
        await using var rig = new RpcJobRig(new RpcJobRigOptions { Attempt = attempt, MaxConcurrentCandidates = 2 });
        rig.Add(101);
        rig.Start();
        Assert.True(attempt.Held.Wait(TimeSpan.FromSeconds(5)));
        // 실행: 같은 PID를 두 번 알리고, 남은 작업이 돌고 있음을 다른 프로세스로 확인한다.
        rig.Offer(101);
        rig.Offer(101);
        rig.Add(102);
        rig.Offer(102);
        RpcJobRig.Until(() => attempt.CountOf(102) == 1 && rig.Job.PendingCount == 1);
        var readsWhileRunning = rig.Processes.DetailReads;
        attempt.Release();
        RpcJobRig.Until(() => rig.Processes.DetailReads == readsWhileRunning + 1 && rig.Job.PendingCount == 0);
        // 확인: 다시 확인은 했지만 이미 시도한 프로세스라 또 주입하지 않는다.
        Assert.Equal(1, attempt.CountOf(101));
    }

    [Fact]
    public async Task LSASS_차례를_기다리는_동안_다른_프로세스가_끝나도_참여를_취소하지_않는다()
    {
        // 준비: LDAP이 LSASS 주입 구간을 잡고 있다.
        var marker = FakeCrashMarkerFile.WithValue(null);
        using var coordinator = LsassCoordinatorTests.Create(marker, new ManualTimeProvider());
        var ldap = await coordinator.EnterAsync("ldap", CancellationToken.None);
        await using var rig = new RpcJobRig(new RpcJobRigOptions { Coordinator = coordinator, MaxConcurrentCandidates = 2 });
        rig.Add(101, ProbeSamples.Missing() with { ImagePath = @"C:\Windows\System32\lsass.exe" });
        rig.Add(102);
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1 && rig.Processes.DetailReads == 2);
        // 실행: 남은 작업 하나가 103을 시작했다면 102의 뒷정리는 끝난 것이다.
        rig.Add(103);
        rig.Offer(103);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 2);
        ldap.Complete(certainFailure: true);
        var whileRpcWaits = marker.Value;
        ldap.Dispose();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 3);
        // 확인: RPC가 참여 중이므로 LDAP 혼자 실패했다고 표시를 지우면 안 된다.
        Assert.Equal(1, whileRpcWaits);
        Assert.Equal(101, rig.Attempt.Requests[^1].ProcessId);
    }
}
