using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.RpcInjection;

public sealed class RpcCandidateTests
{
    // Scenario: RPC-002/S-62 RPC 주입 후보를 같은 기준으로 고른다
    [Fact]
    [Trait("Scenario", "RPC-002/S-62")]
    public async Task Run_MixedCandidates_InjectsOnlyEligibleService()
    {
        await using var rig = new RpcJobRig();
        rig.Add(0);
        rig.Add(4);
        rig.Add(ProbeSamples.SelfPid);
        rig.Add(101, ProbeSamples.Missing() with { ImagePath = ProbeSamples.SelfPath });
        rig.Add(102, ProbeSamples.Protected());
        rig.Add(103, ProbeSamples.Wow64());
        rig.Add(104, ProcessDetail.Gone);
        rig.Add(105, ProbeSamples.Injected());
        rig.Add(106, ProbeSamples.Readable("ntdll.dll"));
        rig.Add(107);

        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1 && rig.Job.PendingCount == 0);

        Assert.Equal(107, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1L, rig.Attempt.Requests[0].CreationTime);
    }

    // Scenario: RPC-002/S-64 모르는 대상 정보가 있으면 주입하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-64")]
    public async Task Run_UnknownDetails_DoesNotConsumeFirstAttempt()
    {
        await using var rig = new RpcJobRig();
        rig.Add(101, ProbeSamples.Missing() with { CreationTime = null });
        rig.Add(102, ProbeSamples.Missing() with { IsProtected = null });
        rig.Add(103, ProbeSamples.Missing() with { IsWow64 = null });
        rig.Add(104, ProbeSamples.Missing() with { CanReceiveRules = null });
        rig.Add(105, ProbeSamples.Missing() with { CanReceiveRules = false });
        rig.Add(106, ProbeSamples.Missing() with { ImagePath = null });
        rig.Start();
        RpcJobRig.Until(() => rig.Processes.DetailReads >= 6 && rig.Job.PendingCount == 0);

        rig.Add(101, ProbeSamples.Missing());
        rig.Offer(101);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1);

        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Job.AttemptedCount);
    }

    // Scenario: RPC-002/S-68 PID 재사용은 생성 시각으로 구분한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-68")]
    public async Task Run_SamePidNewCreationTime_HasANewFirstAttempt()
    {
        await using var rig = new RpcJobRig();
        rig.Add(101);
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1);

        rig.Add(101, ProbeSamples.Missing() with { CreationTime = 2 });
        rig.Offer(101);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 2);

        Assert.Equal([1L, 2L], rig.Attempt.Requests.Select(request => request.CreationTime));
    }
}
