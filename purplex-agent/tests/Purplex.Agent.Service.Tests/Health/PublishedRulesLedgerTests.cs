using System.IO.MemoryMappedFiles;
using System.Security.Principal;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Health;

/// <summary>
/// 규칙 문서를 공유 메모리에 쓰는 경로가 성공할 때만 상태 정보의 규칙 수·버전·배포 시각이 바뀌는지(HEALTH-001 BR-19).
/// 실제 호스트 조립을 쓰고 공유 메모리 이름만 시험 이름(Local)으로 바꾼다. 결과는 조립된 <see cref="IAgentHealthComposer"/>의 상태 정보로만 본다.
/// </summary>
public sealed class PublishedRulesLedgerTests
{
    private static readonly SecurityIdentifier CurrentUser = WindowsIdentity.GetCurrent().User!;
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    // Scenario: HEALTH-001/S-29 규칙 수·버전은 공유 메모리에 마지막으로 쓴 문서의 값이다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-29")]
    public async Task Start_BothDocumentsWritten_HealthReportsCountVersionAndWriteTime()
    {
        using var rig = new PortalRulesRig(Options(Profile("L"), Profile("R")));

        await rig.StartAsync();

        var reached = PortalRig.WaitUntil(() => HealthOf(rig) is { LdapRuleCount: 1, RpcRuleCount: 1 });
        var health = HealthOf(rig);
        Assert.True(reached, "시작 때 쓴 두 문서가 장부에 보이지 않습니다");
        Assert.Equal((1, "4", 1, "6"), (health.LdapRuleCount, health.LdapRuleVersion, health.RpcRuleCount, health.RpcRuleVersion));
        Assert.Equal(HealthSamples.StartedAt, health.LastRuleDeployedAt);
    }

    // Scenario: HEALTH-001/S-29 규칙 수·버전은 공유 메모리에 마지막으로 쓴 문서의 값이다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-29")]
    public async Task Start_MemoryWriteFails_HealthKeepsZeroEmptyAndNoTime()
    {
        var ldap = Profile("L") with { Access = new ChannelAccessPolicy([CurrentUser], []) };
        var rpc = Profile("R") with { Access = new ChannelAccessPolicy([CurrentUser], []) };
        using var ldapHeld = MemoryMappedFile.CreateNew(ldap.Names.MemoryName, 4096);
        using var rpcHeld = MemoryMappedFile.CreateNew(rpc.Names.MemoryName, 4096);
        using var rig = new PortalRulesRig(Options(ldap, rpc));

        await rig.StartAsync();

        rig.Portal.Settle();
        var health = HealthOf(rig);
        Assert.Equal(2, rig.Portal.Reasons.Count(reason => reason.Contains("객체 소유자가 허용되지 않습니다", StringComparison.Ordinal)));
        Assert.Equal((0, string.Empty, 0, string.Empty), (health.LdapRuleCount, health.LdapRuleVersion, health.RpcRuleCount, health.RpcRuleVersion));
        Assert.Null(health.LastRuleDeployedAt);
    }

    private static PortalRulesOptions Options(ChannelProfile ldap, ChannelProfile rpc) => new()
    {
        LdapFile = PortalRuleSamples.L0,
        RpcFile = PortalRuleSamples.R0,
        StartAt = HealthSamples.StartedAt,
        DllConnected = false,
        ConfirmStartup = false,
        LdapMemory = ldap,
        RpcMemory = rpc,
    };

    private static AgentHealth HealthOf(PortalRulesRig rig) =>
        rig.Get<IAgentHealthComposer>().Compose(rig.Portal.Clock.GetUtcNow(), []);

    // 실행마다 겹치지 않는 시험 이름. 현재 계정이 전체 권한을 갖고 관리자 소유도 허용한다.
    private static ChannelProfile Profile(string tag)
    {
        var id = Guid.NewGuid().ToString("N");
        var names = new ChannelNames($@"Local\PurplexTest{tag}{id}", $@"Local\PurplexTest{tag}{id}Changed", $@"\.\pipe\PurplexTest{tag}{id}");
        return new ChannelProfile(names, new ChannelAccessPolicy([CurrentUser], [CurrentUser, Administrators]));
    }
}
