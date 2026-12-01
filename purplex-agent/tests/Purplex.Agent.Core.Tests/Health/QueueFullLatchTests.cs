using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 버퍼 가득 참의 잡아 두기(HEALTH-001 BR-12, BR-14). 계약(Core.Health): <c>IQueueFullSource</c>는 <c>bool QueueFull</c>과 <c>long FullCount</c>(가득 찬 횟수)를 주고,
/// LDAP 수신 버퍼 <c>ReceiveBuffer</c>가 이 포트를 구현한다.
/// </summary>
public sealed class QueueFullLatchTests
{
    private const string LdapFull = "Queue full 상태로 데이터 전송 불가";
    private const string RpcFull = "RPC Queue full 상태로 데이터 전송 불가";

    // Scenario: HEALTH-001/S-17 판정 순간 가득 찬 버퍼는 채널별 글자로 사유를 켠다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-17")]
    [InlineData(true, false, LdapFull)]
    [InlineData(false, true, RpcFull)]
    [InlineData(true, true, LdapFull + "|" + RpcFull)]
    [InlineData(false, false, "")]
    public async Task RunAsync_BuffersFullAtJudgement_SetsChannelReasons(bool ldap, bool rpc, string expected)
    {
        var rig = new HealthRoundRig();
        rig.LdapBuffer.QueueFull = ldap;
        rig.LdapBuffer.FullCount = ldap ? 1 : 0;
        rig.RpcBuffer.QueueFull = rpc;
        rig.RpcBuffer.FullCount = rpc ? 1 : 0;

        await rig.RunOnceAsync();

        Assert.Equal(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), rig.Reasons.Current);
    }

    // Scenario: HEALTH-001/S-17 판정 순간 가득 찬 버퍼는 채널별 글자로 사유를 켠다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-17")]
    public async Task RunAsync_StillFullAcrossJudgements_KeepsReasonOn()
    {
        var rig = new HealthRoundRig();
        rig.LdapBuffer.QueueFull = true;
        rig.LdapBuffer.FullCount = 1;
        var round = rig.Create();

        await rig.RunAt(round, 0);
        await rig.RunAt(round, 30);

        Assert.Equal(LdapFull, rig.Reason(StatusReasonSlot.LdapQueueFull));
    }

    // Scenario: HEALTH-001/S-18 두 판정 사이에 잠깐 가득 찼던 버퍼는 다음 판정에 한 번 보인다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-18")]
    public async Task RunAsync_RealBufferFullBetweenJudgements_ShowsReasonOnceThenClears()
    {
        var rig = new HealthRoundRig();
        var buffer = new ReceiveBuffer(10);
        rig.Inputs = rig.DefaultInputs() with { LdapBuffer = buffer };
        var round = rig.Create();
        await rig.RunAt(round, 0);

        for (var index = 0; index < 11; index++)
        {
            buffer.TryAdd(LdapEvents.Search(id: index));
        }

        Assert.True(buffer.QueueFull);
        Assert.True(buffer.TryTake(out _));
        Assert.True(buffer.TryTake(out _));
        Assert.False(buffer.QueueFull);
        await rig.RunAt(round, 30);
        var atThirty = rig.Reason(StatusReasonSlot.LdapQueueFull);
        await rig.RunAt(round, 60);

        Assert.Equal(LdapFull, atThirty);
        Assert.Null(rig.Reason(StatusReasonSlot.LdapQueueFull));
    }

    // Scenario: HEALTH-001/S-19 켜지지 않은 보호의 버퍼는 보지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-19")]
    public async Task RunAsync_LdapOnlyMode_LeavesRpcFullSlotOffWithoutError()
    {
        var rig = new HealthRoundRig();
        rig.Inputs = rig.DefaultInputs() with { RpcBuffer = null, RpcWal = null };

        await rig.RunOnceAsync();

        Assert.Null(rig.Reason(StatusReasonSlot.RpcQueueFull));
        Assert.Null(rig.Reason(StatusReasonSlot.RpcQueueFailure));
        Assert.Empty(rig.Log.Errors);
        Assert.Single(rig.File.Written);
    }
}
