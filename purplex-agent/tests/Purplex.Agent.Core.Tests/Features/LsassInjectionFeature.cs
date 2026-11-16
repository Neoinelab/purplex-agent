using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Startup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Features;

public sealed class LsassInjectionFeature
{
    // Scenario: RPC-002/S-71 RPC 전용 모드도 LSASS 크래시 방지 표시를 따른다
    [Theory]
    [Trait("Scenario", "RPC-002/S-71")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_CriticalMarkerBlocked_SkipsCriticalTargetButProtectsOtherService(bool corrupt)
    {
        // Given
        var file = FakeCrashMarkerFile.WithValue(3);
        if (corrupt)
        {
            file.SetRaw("not-json");
        }

        var coordinator = LsassCoordinatorTests.Create(file, new ManualTimeProvider());
        coordinator.Skip("ldap");
        await using var rig = new RpcJobRig(coordinator);
        rig.Add(101, ProbeSamples.Missing() with { ImagePath = @"C:\Windows\System32\LSASS.EXE" });
        rig.Add(102);
        // When
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1 && rig.Job.PendingCount == 0);
        // Then
        Assert.Equal(102, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Empty(file.Writes);
    }

    // Scenario: RPC-002/S-72 두 보호의 LSASS 주입이 표시와 잠금을 함께 쓴다
    [Theory]
    [Trait("Scenario", "RPC-002/S-72")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enter_SecondParticipantWaitsAndUnknownOutcome_KeepsSingleIncrement(bool disposeWithoutCompletion)
    {
        // Given
        var file = FakeCrashMarkerFile.WithValue(null);
        var coordinator = LsassCoordinatorTests.Create(file, new ManualTimeProvider());
        var ldap = await coordinator.EnterAsync("ldap", CancellationToken.None);
        // When
        var rpcWaiting = coordinator.EnterAsync("rpc", CancellationToken.None);
        // Then
        Assert.False(rpcWaiting.IsCompleted);
        ldap.Complete(true);
        ldap.Dispose();
        using var rpc = await rpcWaiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(rpc.BlockedReason);
        if (!disposeWithoutCompletion)
        {
            rpc.Complete(false);
        }

        rpc.Dispose();
        Assert.Equal([1], file.Writes);
        Assert.Equal(1, file.Value);
    }
}
