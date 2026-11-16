using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class LsassRollbackTests
{
    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Theory]
    [Trait("Scenario", "RPC-002/S-73")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enter_ExistingProtectionAndCertainNewFailure_RestoresPreviousMarker(bool alreadyStable)
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        using var coordinator = LsassCoordinatorTests.Create(file, clock);
        coordinator.Skip("rpc");
        coordinator.Reconnect("ldap");
        coordinator.ProtectionAdded("ldap");
        if (alreadyStable)
        {
            clock.Advance(TimeSpan.FromMinutes(10));
            coordinator.Tick();
        }

        using (var rpc = await coordinator.EnterAsync("rpc", CancellationToken.None))
        {
            rpc.Complete(true);
        }

        Assert.Equal(alreadyStable ? null : 1, file.Value);
    }

    // Scenario: RPC-002/S-72 두 보호의 LSASS 주입이 표시와 잠금을 함께 쓴다
    [Fact]
    [Trait("Scenario", "RPC-002/S-72")]
    public async Task Enter_PreviousSuccessfulWindow_DoesNotPreventNewWindowRollback()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(null);
        using var coordinator = LsassCoordinatorTests.Create(file, clock);
        using (var ldap = await coordinator.EnterAsync("ldap", CancellationToken.None))
        {
            ldap.Complete(false);
        }
        using (var rpc = await coordinator.EnterAsync("rpc", CancellationToken.None))
        {
            rpc.Complete(false);
        }
        coordinator.ProtectionAdded("ldap");
        coordinator.ProtectionAdded("rpc");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();
        Assert.Null(file.Value);

        using (var rpc = await coordinator.EnterAsync("rpc", CancellationToken.None))
        {
            rpc.Complete(true);
        }

        Assert.Null(file.Value);
    }
}
