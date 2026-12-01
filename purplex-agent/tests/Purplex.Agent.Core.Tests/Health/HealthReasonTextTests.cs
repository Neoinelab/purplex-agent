using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>판정이 켜는 새 사유 여섯 개의 글자(HEALTH-001 BR-1, BR-8, BR-9, BR-12, BR-13).</summary>
public sealed class HealthReasonTextTests
{
    // Scenario: HEALTH-001/S-02 새 사유 여섯 개의 글자는 스펙 표와 같다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-02")]
    [InlineData("no-lsass", StatusReasonSlot.LsassMissing, "AD server down: LSASS process not found")]
    [InlineData("port-refused", StatusReasonSlot.Port445, "AD server down: port 445 unreachable")]
    [InlineData("ldap-wal-io", StatusReasonSlot.LdapQueueFailure, "LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)")]
    [InlineData("rpc-wal-disk", StatusReasonSlot.RpcQueueFailure, "RPC queue failure: WAL에 쓰지 못했습니다 (디스크 사용률 상한)")]
    [InlineData("ldap-full", StatusReasonSlot.LdapQueueFull, "Queue full 상태로 데이터 전송 불가")]
    [InlineData("rpc-full", StatusReasonSlot.RpcQueueFull, "RPC Queue full 상태로 데이터 전송 불가")]
    public async Task RunAsync_OneProblem_SetsSpecTextInItsSlot(string problem, StatusReasonSlot slot, string text)
    {
        var rig = new HealthRoundRig();
        Given(rig, problem);

        await rig.RunOnceAsync();

        Assert.Equal(text, rig.Reason(slot));
        Assert.Equal([text], rig.Reasons.Current);
    }

    // Scenario: HEALTH-001/S-02 새 사유 여섯 개의 글자는 스펙 표와 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-02")]
    public void DiskLimitCause_IsSpecText()
    {
        Assert.Equal("디스크 사용률 상한", HealthReasonTexts.DiskLimitCause);
    }

    private static void Given(HealthRoundRig rig, string problem)
    {
        switch (problem)
        {
            case "no-lsass":
                rig.Processes.Clear();
                rig.Processes.Add(4, "System", new Purplex.Agent.Core.Probing.ProcessDetail { CanReceiveRules = false });
                break;
            case "port-refused":
                rig.Port.Reachable = false;
                break;
            case "ldap-wal-io":
                rig.LdapWal.Fail("IOException");
                break;
            case "rpc-wal-disk":
                rig.RpcWal.Fail(HealthReasonTexts.DiskLimitCause);
                break;
            case "ldap-full":
                rig.LdapBuffer.QueueFull = true;
                rig.LdapBuffer.FullCount = 1;
                break;
            case "rpc-full":
                rig.RpcBuffer.QueueFull = true;
                rig.RpcBuffer.FullCount = 1;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(problem));
        }
    }
}
