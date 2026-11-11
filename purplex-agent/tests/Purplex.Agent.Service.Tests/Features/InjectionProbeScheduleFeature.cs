using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 주입 조사 작업은 보호 모드와 주기에 맞춰 돌고, 멈추면 취소되며, 상태를 읽어도 조사가 늘지 않는다(RPC-002 3.3·3.5절).
/// 대체: 프로세스 정보 포트(Fake), 시계(Fake). 등록 함수로 조립한 서비스 목록에서 조사 작업을 꺼내 시작·멈춘다.
/// </summary>
public sealed class InjectionProbeScheduleFeature : IAsyncDisposable
{
    private ProbeWiringRig? _rig;

    public async ValueTask DisposeAsync()
    {
        if (_rig is not null)
        {
            await _rig.DisposeAsync();
        }
    }

    // Scenario: RPC-002/S-12 보호 모드와 주기에 따라 조사하거나 조사하지 않는다
    [Theory]
    [Trait("Scenario", "RPC-002/S-12")]
    [InlineData(ProtectionMode.Both, 60, 2)]
    [InlineData(ProtectionMode.Rpc, 60, 2)]
    [InlineData(ProtectionMode.Ldap, 60, 0)]
    [InlineData(ProtectionMode.Both, 0, 0)]
    [InlineData(ProtectionMode.Both, -5, 0)]
    public void Job_ModeAndInterval_DecideWhetherItScans(ProtectionMode mode, int intervalSec, int expectedReads)
    {
        // Given
        var rig = GivenStartedJob(mode, intervalSec);
        // When
        WhenClockMovesBy60SecondsTwice(rig, expectedReads > 0);
        // Then
        Assert.Equal(expectedReads, rig.Port.CompletedLists);
    }

    // Scenario: RPC-002/S-13 첫 조사는 시작하고 한 주기 뒤에 한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-13")]
    public void Job_JustStarted_DoesNotScanBeforeOneInterval()
    {
        // Given
        var rig = GivenStartedJob(ProtectionMode.Both, 60);
        // When
        rig.Driver.Pass(59);
        // Then
        Assert.Equal(0, rig.Port.StartedLists);
    }

    // Scenario: RPC-002/S-16 조사 작업을 멈추면 진행 중인 조사를 취소하고 캐시를 바꾸지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-16")]
    public async Task Job_StoppedDuringScan_CancelsAndKeepsPreviousCache()
    {
        // Given
        var rig = Prepare(ProtectionMode.Both, 60);
        rig.Port.Add(1234, "spoolsv.exe", ProbeSamples.Missing());
        rig.Port.Add(2210, "svchost.exe", ProbeSamples.Missing());
        rig.Port.BlockUntilCancelledFrom(2);
        rig.Start();
        rig.Driver.Tick(60);
        var firstResult = rig.Cache.Latest;
        rig.Driver.Pass(60);
        Assert.True(SpinWait.SpinUntil(() => rig.Port.StartedLists >= 2, TimeSpan.FromSeconds(10)));
        // When
        var stop = rig.Job.StopAsync();
        // Then
        await stop.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Same(firstResult, rig.Cache.Latest);
        Assert.Equal(2, rig.Cache.Latest?.Result.CountOf(ProcessClass.Missing));
    }

    // Scenario: RPC-002/S-29 상태를 여러 번 읽어도 프로세스 정보 포트 호출이 늘지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-29")]
    public void Status_ReadTenTimes_DoesNotCallThePortAgain()
    {
        // Given
        var rig = GivenStartedJob(ProtectionMode.Both, 60);
        rig.Driver.Tick(60);
        var listsBefore = rig.Port.StartedLists;
        var detailsBefore = rig.Port.DetailReads;
        // When
        for (var index = 0; index < 10; index++)
        {
            _ = rig.Reasons.Current;
            _ = rig.Cache.InjectedCount;
            _ = rig.Cache.MissingCount;
        }

        // Then
        Assert.Equal(listsBefore, rig.Port.StartedLists);
        Assert.Equal(detailsBefore, rig.Port.DetailReads);
    }

    private ProbeWiringRig Prepare(ProtectionMode mode, int intervalSec)
    {
        _rig = new ProbeWiringRig(mode, intervalSec);
        return _rig;
    }

    private ProbeWiringRig GivenStartedJob(ProtectionMode mode, int intervalSec)
    {
        var rig = Prepare(mode, intervalSec);
        rig.Start();
        return rig;
    }

    private static void WhenClockMovesBy60SecondsTwice(ProbeWiringRig rig, bool scansExpected)
    {
        if (scansExpected)
        {
            rig.Driver.Tick(60);
            rig.Driver.Tick(60);
        }
        else
        {
            rig.Driver.Pass(60);
            rig.Driver.Pass(60);
        }
    }
}
