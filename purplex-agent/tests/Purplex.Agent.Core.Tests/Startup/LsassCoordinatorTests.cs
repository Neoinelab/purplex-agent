using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class LsassCoordinatorTests
{
    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public void Reconnect_AllParticipantsMustReportAndRemainStableBeforeDelete()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        var coordinator = Create(file, clock);
        coordinator.Reconnect("ldap");
        coordinator.ProtectionAdded("ldap");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();
        Assert.Equal(1, file.Value);

        coordinator.Reconnect("rpc");
        coordinator.ProtectionAdded("rpc");
        clock.Advance(TimeSpan.FromMinutes(9));
        coordinator.ProtectionRemoved("ldap");
        clock.Advance(TimeSpan.FromMinutes(1));
        coordinator.Tick();
        Assert.Equal(1, file.Value);
        coordinator.ProtectionAdded("ldap");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Null(file.Value);
        Assert.Empty(file.Writes);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public async Task Enter_AllAttemptsCertainlyFailed_RestoresPreviousMarker()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        var coordinator = Create(file, clock);
        using (var ldap = await coordinator.EnterAsync("ldap", CancellationToken.None))
        {
            ldap.Complete(true);
        }

        Assert.Equal(2, file.Value);
        using (var rpc = await coordinator.EnterAsync("rpc", CancellationToken.None))
        {
            rpc.Complete(true);
        }

        Assert.Equal(1, file.Value);
        Assert.Equal([2, 1], file.Writes);
    }

    internal static LsassInjectionCoordinator Create(FakeCrashMarkerFile file, ManualTimeProvider clock)
    {
        var log = new ListAgentLog();
        var marker = new CrashMarkerKeeper(file, new PathServices(clock, log, new StatusReasons(log)));
        return new LsassInjectionCoordinator(marker, ["ldap", "rpc"]);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public void ReportRpcProtection_OnlyBoundProcessCanStartStableTime()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        var coordinator = Create(file, clock);
        coordinator.Skip("ldap");
        coordinator.Reconnect("rpc");
        coordinator.BindCriticalProcess(101, 1);

        coordinator.ReportRpcProtection(999, true);
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();
        Assert.Equal(1, file.Value);
        coordinator.ReportRpcProtection(101, true);
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Null(file.Value);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public void BindCriticalProcess_EarlyReportIsUsedOnlyForItsProcessGeneration()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        var coordinator = Create(file, clock);
        coordinator.Skip("ldap");
        coordinator.Reconnect("rpc");
        coordinator.ReportRpcProtection(101, true);
        coordinator.BindCriticalProcess(101, 1);
        clock.Advance(TimeSpan.FromMinutes(9));

        coordinator.BindCriticalProcess(101, 2);
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();
        Assert.Equal(1, file.Value);
        coordinator.ReportRpcProtection(101, true);
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Null(file.Value);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Theory]
    [Trait("Scenario", "RPC-002/S-73")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportRpcConnection_OnlyReconnectCanUseConnectionAsProtectionEvidence(bool reconnect)
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(reconnect ? 1 : null);
        var coordinator = Create(file, clock);
        coordinator.Skip("ldap");
        coordinator.BindCriticalProcess(101, 1);
        if (reconnect)
        {
            coordinator.Reconnect("rpc");
        }
        else
        {
            using var lease = await coordinator.EnterAsync("rpc", CancellationToken.None);
            lease.Complete(false);
        }

        coordinator.ReportRpcConnection(101);
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Equal(reconnect ? null : 1, file.Value);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public async Task Enter_LateParticipantAfterStableDeletion_CreatesFreshMarker()
    {
        var clock = new ManualTimeProvider();
        var file = FakeCrashMarkerFile.WithValue(1);
        var coordinator = Create(file, clock);
        coordinator.Skip("rpc");
        coordinator.Reconnect("ldap");
        coordinator.ProtectionAdded("ldap");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();
        Assert.Null(file.Value);

        using (var lease = await coordinator.EnterAsync("rpc", CancellationToken.None))
        {
            lease.Complete(false);
        }

        Assert.Equal(1, file.Value);
        Assert.Equal([1], file.Writes);
        coordinator.ProtectionAdded("rpc");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Null(file.Value);
    }

    // Scenario: RPC-002/S-73 재연결과 보호 보고에 따라 공용 표시를 정리한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-73")]
    public void Reconnect_CorruptMarker_IsNotDeletedBySuccessfulReports()
    {
        var clock = new ManualTimeProvider();
        var file = new FakeCrashMarkerFile();
        file.SetRaw("broken-marker");
        var coordinator = Create(file, clock);
        coordinator.Reconnect("ldap");
        coordinator.Reconnect("rpc");

        coordinator.ProtectionAdded("ldap");
        coordinator.ProtectionAdded("rpc");
        clock.Advance(TimeSpan.FromMinutes(10));
        coordinator.Tick();

        Assert.Equal(0, file.DeleteCalls);
        Assert.Equal("broken-marker", System.Text.Encoding.UTF8.GetString(file.Read().Bytes!));
    }
}
