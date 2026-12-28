using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// WAL 묶음 쓰기 3번 실패를 큐 실패 사유로 옮기기(HEALTH-001 BR-13, BR-14). 실제 EventWal과 임시 폴더를 쓴다.
/// 계약(Core.Wal): <c>EventWal : IQueueFailureSource</c>. <c>ReadQueueFailures()</c>는 3번 실패해 잃은 묶음 수와 마지막 원인
/// (예외 형식 이름 또는 <c>디스크 사용률 상한</c>)을 준다.
/// </summary>
public sealed class QueueFailureLatchTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: HEALTH-001/S-20 WAL 묶음 쓰기가 3번 실패하면 그 채널의 큐 실패 사유가 켜진다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-20")]
    [InlineData("ldap-io", "LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)")]
    [InlineData("ldap-io-then-disk", "LDAP queue failure: WAL에 쓰지 못했습니다 (디스크 사용률 상한)")]
    [InlineData("rpc-access", "RPC queue failure: WAL에 쓰지 못했습니다 (UnauthorizedAccessException)")]
    [InlineData("ldap-two-failures", "")]
    public async Task RunAsync_WalFailuresSinceLastJudgement_SetsQueueFailureReason(string failures, string expected)
    {
        await using var ldap = NewWal(EventOrigin.Ldap);
        await using var rpc = NewWal(EventOrigin.Rpc);
        var rig = new HealthRoundRig();
        rig.Inputs = rig.DefaultInputs() with { LdapWal = ldap.Wal, RpcWal = rpc.Wal };
        var round = rig.Create();
        await rig.RunAt(round, 0);

        GivenFailures(failures, ldap, rpc);
        await rig.RunAt(round, 30);

        var actual = new[] { rig.Reason(StatusReasonSlot.LdapQueueFailure), rig.Reason(StatusReasonSlot.RpcQueueFailure) };
        Assert.Equal(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), actual.OfType<string>());
    }

    // Scenario: HEALTH-001/S-22 다음 주기에 실패가 없으면 큐 실패 사유가 꺼진다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-22")]
    public async Task RunAsync_NoFailureInNextPeriod_ClearsReasonAndLogsOnce()
    {
        const string text = "LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)";
        var rig = new HealthRoundRig();
        var round = rig.Create();
        await rig.RunAt(round, 0);
        rig.LdapWal.Fail("IOException");
        await rig.RunAt(round, 30);
        Assert.Equal(text, rig.Reason(StatusReasonSlot.LdapQueueFailure));

        await rig.RunAt(round, 60);

        Assert.Null(rig.Reason(StatusReasonSlot.LdapQueueFailure));
        Assert.Single(rig.Log.Infos, line => line == "상태 사유 해제: " + text);
    }

    private WalRig NewWal(EventOrigin channel) =>
        new(new WalRigSetup { Folder = _temp.PathOf(channel == EventOrigin.Ldap ? "ldap-queue" : "rpc-queue"), Channel = channel });

    private static void GivenFailures(string failures, WalRig ldap, WalRig rpc)
    {
        switch (failures)
        {
            case "ldap-io":
                ldap.Files.FailFlushes = 3;
                WalBatches.Lose(ldap, WalSamples.Ldap("A"));
                break;
            case "ldap-io-then-disk":
                ldap.Files.FailFlushes = 3;
                WalBatches.Lose(ldap, WalSamples.Ldap("A"));
                ldap.Drive.UsePercent(96);
                WalBatches.HoldAtDiskLimit(ldap, WalSamples.Ldap("B"));
                break;
            case "rpc-access":
                rpc.Files.FlushError = new UnauthorizedAccessException("쓰기 거부 흉내");
                rpc.Files.FailFlushes = 3;
                WalBatches.Lose(rpc, WalSamples.Rpc("10.0.0.1"));
                break;
            case "ldap-two-failures":
                ldap.Files.FailFlushes = 2;
                WalBatches.WriteAfterTwoFailures(ldap, WalSamples.Ldap("A"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(failures));
        }
    }
}
