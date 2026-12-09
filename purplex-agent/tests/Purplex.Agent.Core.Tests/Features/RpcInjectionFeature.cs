using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Features;

public sealed class RpcInjectionFeature
{
    // Scenario: RPC-002/S-65 등록 중 생성과 전체 조회가 겹쳐도 한 번만 시도한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-65")]
    public async Task Run_CreationDuringSubscriptionAndInitialSweep_InjectsOnce()
    {
        // Given
        await using var rig = new RpcJobRig();
        rig.Source.DuringStart = sink =>
        {
            rig.Add(101);
            sink.Offer(new ProcessEntry(101, "svc101.exe"));
        };
        // When
        rig.Start();
        RpcJobRig.Until(() => rig.Processes.CompletedLists == 1 && rig.Attempt.Requests.Length == 1 && rig.Job.PendingCount == 0);
        // Then
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Job.AttemptedCount);
    }

    // Scenario: RPC-002/S-66 늦게 RPC 모듈을 불러온 프로세스에 첫 주입을 한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-66")]
    public async Task Offer_AfterRpcRuntimeAppears_MakesFirstAttempt()
    {
        // Given
        await using var rig = new RpcJobRig();
        rig.Add(101, ProbeSamples.Readable("ntdll.dll"));
        rig.Start();
        RpcJobRig.Until(() => rig.Processes.DetailReads == 1);
        rig.Add(101, ProbeSamples.Missing());
        // When
        rig.Offer(101);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1);
        // Then
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
    }

    // Scenario: RPC-002/S-67 실패한 프로세스는 알림으로는 다시 시도하지 않고 확실한 실패만 정기 조사가 다시 시도한다
    [Theory]
    [Trait("Scenario", "RPC-002/S-67")]
    [InlineData("failure", 2)]
    [InlineData("timeout", 1)]
    [InlineData("exception", 1)]
    public async Task Offer_FailedAttemptThenRepeatedDiscovery_RetriesOnlyCertainFailureFromProbe(string outcome, int attemptsAfterProbe)
    {
        // Given
        await using var rig = new RpcJobRig(new RpcJobRigOptions { ProbeIntervalSec = 60 });
        var probe = new ProbeClockDriver(rig.Clock, rig.Processes, rig.Recorder.Cache);
        rig.Add(101);
        rig.Attempt.Result = AttemptResult.Failure(outcome == "timeout" ? AttemptSteps.WaitThread : AttemptSteps.OpenTarget, 5);
        rig.Attempt.Failure = outcome == "exception" ? new IOException("비밀 경로") : null;
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1 && rig.Log.Warnings.Count > 0);
        probe.WaitUntilArmed();
        var before = rig.Processes.DetailReads;
        rig.Source.Publish(101);
        rig.Offer(101);
        RpcJobRig.Until(() => rig.Processes.DetailReads > before && rig.Job.PendingCount == 0);
        var attemptsAfterNotice = rig.Attempt.Requests.Length;
        // When
        probe.Tick(60);
        rig.Add(900);
        rig.Source.Publish(900);
        // 요청은 결과나 예외가 나오기 전에 기록된다. 900의 경고까지 기다려야 정리 때의 취소와 예외가 겹치지 않는다.
        RpcJobRig.Until(() => rig.Log.Warnings.Any(line => line.Contains("900", StringComparison.Ordinal)));
        // Then
        Assert.Equal(1, attemptsAfterNotice);
        Assert.Equal(attemptsAfterProbe, rig.Attempt.Requests.Count(request => request.ProcessId == 101));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.Contains("비밀 경로", StringComparison.Ordinal));
        Assert.Equal(2, rig.Job.AttemptedCount);
    }

    // Scenario: RPC-002/S-74 대기열 한도와 중복 제거가 첫 시도 기회를 보존한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-74")]
    public async Task Offer_FullQueue_DropsWithoutUsingFirstAttemptAndBoundsWarnings()
    {
        // Given
        await using var rig = new RpcJobRig();
        rig.Add(101);
        rig.Attempt.Release.Reset();
        rig.Start();
        Assert.True(rig.Attempt.Entered.Wait(TimeSpan.FromSeconds(5)));
        for (var pid = 1000; pid < 2024; pid++)
        {
            rig.Add(pid);
            rig.Offer(pid);
            rig.Offer(pid);
        }

        rig.Add(3000);
        // When
        rig.Offer(3000);
        rig.Offer(3000);
        // Then
        Assert.Equal(1024, rig.Job.PendingCount);
        Assert.Single(rig.Log.Warnings);
        Assert.Equal(1, rig.Job.AttemptedCount);
        rig.Attempt.Release.Set();
        RpcJobRig.Until(() => rig.Job.PendingCount == 0 && rig.Attempt.Requests.Length == 1025);
        rig.Offer(3000);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1026);
        Assert.Equal(3000, rig.Attempt.Requests[^1].ProcessId);
    }
}
