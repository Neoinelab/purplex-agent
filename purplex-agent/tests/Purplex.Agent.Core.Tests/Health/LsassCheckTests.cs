using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>LSASS 검사(HEALTH-001 BR-8, BR-11, BR-3, 4.7절 H6).</summary>
public sealed class LsassCheckTests
{
    private const string LsassMissing = "AD server down: LSASS process not found";

    private static readonly ProcessDetail NotRpc = new() { CanReceiveRules = false };

    private static void GivenProcesses(HealthRoundRig rig, params string[] names)
    {
        rig.Processes.Clear();
        for (var index = 0; index < names.Length; index++)
        {
            rig.Processes.Add(100 + index, names[index], NotRpc);
        }
    }

    // Scenario: HEALTH-001/S-09 프로세스 목록에서 lsass.exe를 이름으로 찾는다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-09")]
    [InlineData("lsass.exe", null)]
    [InlineData("LSASS.EXE", null)]
    [InlineData("services.exe", LsassMissing)]
    [InlineData("lsass.exe.bak", LsassMissing)]
    public async Task RunAsync_ProcessNames_SetsLsassSlotOnlyWhenNoExactName(string second, string? expected)
    {
        var rig = new HealthRoundRig();
        GivenProcesses(rig, "System", second);

        await rig.RunOnceAsync();

        Assert.Equal(expected, rig.Reason(StatusReasonSlot.LsassMissing));
    }

    // Scenario: HEALTH-001/S-10 LSASS가 다시 보이면 다음 판정에서 사유가 꺼진다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-10")]
    public async Task RunAsync_LsassBackAtThirty_ClearsSlotAndLogsOnce()
    {
        var rig = new HealthRoundRig();
        GivenProcesses(rig, "System");
        var round = rig.Create();
        await rig.RunAt(round, 0);
        Assert.Equal(LsassMissing, rig.Reason(StatusReasonSlot.LsassMissing));

        GivenProcesses(rig, "System", "lsass.exe");
        await rig.RunAt(round, 30);

        Assert.Null(rig.Reason(StatusReasonSlot.LsassMissing));
        Assert.Equal("running", rig.LastWritten("status"));
        Assert.Single(rig.Log.Infos, line => line == "상태 사유 해제: " + LsassMissing);
    }

    // Scenario: HEALTH-001/S-11 프로세스 목록을 읽지 못하면 사유를 그대로 두고 경고를 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-11")]
    public async Task RunAsync_ListFailsTwice_KeepsReasonAndWarnsOnce()
    {
        var rig = new HealthRoundRig();
        GivenProcesses(rig, "System");
        var round = rig.Create();
        await rig.RunAt(round, 0);

        rig.Processes.ListErrorCode = 5;
        await rig.RunAt(round, 30);
        await rig.RunAt(round, 60);

        Assert.Equal(LsassMissing, rig.Reason(StatusReasonSlot.LsassMissing));
        Assert.Single(rig.Log.Warnings, line => line == "상태 검사를 하지 못했습니다 (LSASS): 오류 5");
    }

    // Scenario: HEALTH-001/S-11 프로세스 목록을 읽지 못하면 사유를 그대로 두고 경고를 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-11")]
    public async Task RunAsync_ListThrows_KeepsSlotOffAndWarnsWithExceptionName()
    {
        var rig = new HealthRoundRig();
        rig.Processes.FailNextListWith(new UnauthorizedAccessException("목록 읽기 거부 흉내"));

        await rig.RunOnceAsync();

        Assert.Null(rig.Reason(StatusReasonSlot.LsassMissing));
        Assert.Contains("상태 검사를 하지 못했습니다 (LSASS): UnauthorizedAccessException", rig.Log.Warnings);
    }
}
