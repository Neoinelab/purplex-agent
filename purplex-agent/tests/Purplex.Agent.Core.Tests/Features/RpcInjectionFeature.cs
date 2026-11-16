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

    // Scenario: RPC-002/S-67 실패한 프로세스에는 다시 시도하지 않는다
    [Theory]
    [Trait("Scenario", "RPC-002/S-67")]
    [InlineData("failure")]
    [InlineData("timeout")]
    [InlineData("exception")]
    public async Task Offer_FailedAttemptThenRepeatedDiscovery_DoesNotRetry(string outcome)
    {
        // Given
        await using var rig = new RpcJobRig();
        rig.Add(101);
        rig.Attempt.Result = AttemptResult.Failure(outcome == "timeout" ? AttemptSteps.WaitThread : AttemptSteps.OpenTarget, 5);
        rig.Attempt.Failure = outcome == "exception" ? new IOException("비밀 경로") : null;
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1 && rig.Log.Warnings.Count > 0);
        var before = rig.Processes.DetailReads;
        // When
        rig.Source.Publish(101);
        rig.Offer(101);
        RpcJobRig.Until(() => rig.Processes.DetailReads > before && rig.Job.PendingCount == 0);
        // Then
        Assert.Single(rig.Attempt.Requests);
        Assert.DoesNotContain(rig.Log.Warnings, line => line.Contains("비밀 경로", StringComparison.Ordinal));
        Assert.Equal(1, rig.Job.AttemptedCount);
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
