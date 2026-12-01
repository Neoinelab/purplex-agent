using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>445 검사(HEALTH-001 BR-9, BR-11, 4.7절 H6).</summary>
public sealed class Port445CheckTests
{
    private const string Unreachable = "AD server down: port 445 unreachable";

    // 가짜 445 연결의 결과 false는 연결 거부, 2,000ms 안에 응답 없음, 그 밖의 소켓 오류를 모두 뜻한다(포트 계약).
    // Scenario: HEALTH-001/S-12 445 연결 결과로 사유를 켜고 끈다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-12")]
    [InlineData(true, true, null)]
    [InlineData(true, false, Unreachable)]
    [InlineData(false, true, null)]
    public async Task RunAsync_ConnectResultAtThirty_SetsOrClearsSlot(bool offBefore, bool reachable, string? expected)
    {
        var rig = new HealthRoundRig();
        rig.Port.Reachable = offBefore;
        var round = rig.Create();
        await rig.RunAt(round, 0);
        Assert.Equal(offBefore ? null : Unreachable, rig.Reason(StatusReasonSlot.Port445));

        rig.Port.Reachable = reachable;
        await rig.RunAt(round, 30);

        Assert.Equal(expected, rig.Reason(StatusReasonSlot.Port445));
    }

    // Scenario: HEALTH-001/S-12 445 연결 결과로 사유를 켜고 끈다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-12")]
    public async Task RunAsync_Check_AsksLoopbackPort445WithTwoSecondLimit()
    {
        var rig = new HealthRoundRig();

        await rig.RunOnceAsync();

        Assert.Equal([(445, TimeSpan.FromMilliseconds(2000))], rig.Port.Requests);
    }

    // Scenario: HEALTH-001/S-13 소켓 오류가 아닌 예외면 445 사유를 그대로 두고 경고를 남긴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-13")]
    public async Task RunAsync_ProbeThrowsNonSocketException_KeepsSlotOffAndWarns()
    {
        var rig = new HealthRoundRig();
        rig.Port.Failure = new NotSupportedException("소켓을 만들 수 없음 흉내");

        await rig.RunOnceAsync();

        Assert.Null(rig.Reason(StatusReasonSlot.Port445));
        Assert.Single(rig.Log.Warnings, line => line == "상태 검사를 하지 못했습니다 (445): NotSupportedException");
    }

    // Scenario: HEALTH-001/S-13 소켓 오류가 아닌 예외면 445 사유를 그대로 두고 경고를 남긴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-13")]
    public async Task RunAsync_ProbeThrowsWhileReasonOn_KeepsReasonAndWarnsOnlyOnceUntilSuccess()
    {
        var rig = new HealthRoundRig();
        rig.Port.Reachable = false;
        var round = rig.Create();
        await rig.RunAt(round, 0);

        rig.Port.Failure = new NotSupportedException("소켓을 만들 수 없음 흉내");
        await rig.RunAt(round, 30);
        await rig.RunAt(round, 60);

        Assert.Equal(Unreachable, rig.Reason(StatusReasonSlot.Port445));
        Assert.Single(rig.Log.Warnings, line => line.StartsWith("상태 검사를 하지 못했습니다 (445)", StringComparison.Ordinal));
    }
}
