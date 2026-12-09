using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 그룹 조건 규칙이 있는 실제 호스트(<see cref="PortalRulesRig"/>)를 계정 조회만 바꿔 띄운다(AGT-002).
/// 시작 때 쓴 문서는 DLL이 확인한 상태이고 DLL은 그 뒤로 시험이 정하기 전에는 답하지 않는다.
/// </summary>
internal static class GroupSidHost
{
    public static async Task<PortalRulesRig> StartAsync(ScriptedSidResolver resolver, PortalRulesOptions? options = null)
    {
        var rig = new PortalRulesRig((options ?? new PortalRulesOptions { Mode = "Ldap" }) with
        {
            LdapFile = GroupSidSamples.GroupRules("v1", GroupSidSamples.Helpdesk),
            SidResolver = resolver,
        });
        await rig.StartAsync();
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending is null && rig.Ldap.Writes.Count == 1), "시작 문서의 확인이 끝나지 않았습니다");
        return rig;
    }

    /// <summary>기본 다시 조회 주기(600초)를 지나게 한다. 앞부분은 한 번에 건너뛰고 마지막 2초만 타이머를 깨우며 옮긴다.</summary>
    public static void PassRefreshInterval(this PortalRulesRig rig)
    {
        var clock = rig.Portal.Clock;
        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromSeconds(599));
        rig.Advance(2);
    }

    public static void WaitForWrites(this PortalRulesRig rig, int count) =>
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == count), $"공유 메모리 쓰기가 {count}번이 아닙니다: {rig.Ldap.Writes.Count}");
}
