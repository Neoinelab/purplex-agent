using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 상태 정보의 연결 여부·RPC 주입 수·디버그 모드(HEALTH-001 BR-20~BR-22).
/// 계약(Core.Health): <c>LdapInjectionState : IProtectionEventSink</c>(인수 없는 생성자, <c>bool Injected</c>), <c>IPortalLinkState.Connected</c>.
/// </summary>
public sealed class AgentHealthFlagTests
{
    // Scenario: HEALTH-001/S-30 연결 여부 세 가지
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-30")]
    [InlineData(ProtectionMode.Both, false, true)]
    [InlineData(ProtectionMode.Both, true, false)]
    [InlineData(ProtectionMode.Rpc, false, false)]
    public void Compose_LdapProtectionNotices_DecidesDllInjected(ProtectionMode mode, bool removedAfter, bool expected)
    {
        var rig = new HealthComposerRig();
        rig.Injection.OnProtectionAdded();
        if (removedAfter)
        {
            rig.Injection.OnProtectionRemoved("DLL이 보호를 멈춤 흉내");
        }

        var health = rig.Compose(mode);

        Assert.Equal(expected, health.DllInjected);
    }

    // Scenario: HEALTH-001/S-30 연결 여부 세 가지
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-30")]
    [InlineData(null, true)]
    [InlineData(StatusReasonSlot.RpcCollector, false)]
    [InlineData(StatusReasonSlot.LdapCollector, false)]
    public void Compose_CollectorSlots_DecidesGrpcConnected(StatusReasonSlot? slot, bool expected)
    {
        var rig = new HealthComposerRig();
        if (slot is { } on)
        {
            rig.Reasons.Set(on, "Collector disconnected after 3 consecutive attempts: rpc - 연결 거부");
        }

        var health = rig.Compose();

        Assert.Equal(expected, health.GrpcConnected);
    }

    // Scenario: HEALTH-001/S-30 연결 여부 세 가지
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-30")]
    [InlineData(true)]
    [InlineData(false)]
    public void Compose_PortalLink_CopiesPortalConnected(bool connected)
    {
        var rig = new HealthComposerRig();
        rig.Portal.Connected = connected;

        var health = rig.Compose();

        Assert.Equal(connected, health.PortalConnected);
    }

    // Scenario: HEALTH-001/S-31 RPC 주입 수는 마지막 조사 결과다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-31")]
    [InlineData("success", 18, 2)]
    [InlineData("failure", 0, 0)]
    [InlineData("none", 0, 0)]
    public void Compose_LastProbe_ReportsInjectedAndMissingCounts(string probe, int injected, int missing)
    {
        var rig = new HealthComposerRig();
        if (probe == "success")
        {
            rig.Probes.Replace(ScanResult.Success(Processes(ProcessClass.Injected, 18, 1000).Concat(Processes(ProcessClass.Missing, 2, 2000))), rig.Clock.GetUtcNow());
        }
        else if (probe == "failure")
        {
            rig.Probes.Replace(ScanResult.Success(Processes(ProcessClass.Injected, 5, 1000)), rig.Clock.GetUtcNow());
            rig.Probes.Replace(ScanResult.Failure("프로세스 목록을 읽지 못했습니다 (오류 5)"), rig.Clock.GetUtcNow());
        }

        var health = rig.Compose();

        Assert.Equal((injected, missing), (health.RpcInjectedCount, health.RpcMissingCount));
    }

    // Scenario: HEALTH-001/S-31 RPC 주입 수는 마지막 조사 결과다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-31")]
    public void Compose_ProbedButRpcOff_ReportsZeroCounts()
    {
        var rig = new HealthComposerRig();
        rig.Probes.Replace(ScanResult.Success(Processes(ProcessClass.Injected, 3, 1000)), rig.Clock.GetUtcNow());

        var health = rig.Compose(ProtectionMode.Ldap);

        Assert.Equal((0, 0), (health.RpcInjectedCount, health.RpcMissingCount));
    }

    // Scenario: HEALTH-001/S-32 디버그 모드는 지금 로그 수준을 따른다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-32")]
    public void Compose_BeforeAndAfterPortalLevelChange_FollowsCurrentLevel()
    {
        var rig = new HealthComposerRig();
        var handler = new LogLevelHandler(rig.LogLevel, new FakeLogDrive(10), 95);
        var before = rig.Compose();

        handler.Handle(LogSamples.Content("""{"messageType":"log_level_change","data":{"level":"DEBUG"}}"""));
        var after = rig.Compose();

        Assert.Equal(AgentLogLevel.Debug, rig.LogLevel.Current);
        Assert.Equal((false, true), (before.DebugMode, after.DebugMode));
        Assert.Equal((AgentLogLevel.Information, AgentLogLevel.Debug), (before.LogLevel, after.LogLevel));
    }

    private static IEnumerable<ClassifiedProcess> Processes(ProcessClass kind, int count, int firstPid) =>
        Enumerable.Range(0, count).Select(index => new ClassifiedProcess(kind, new RpcProcess($"svc{index}.exe", firstPid + index)));
}
