using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Rules;

/// <summary>그룹 이름의 조회 결과와 기억한 SID(AGT-002 BR-1~BR-4).</summary>
public sealed class GroupSidMemoryTests
{
    // Scenario: AGT-002/S-01 조회 결과에 따라 이름을 SID로 바꾸거나 그대로 둔다
    [Theory]
    [Trait("Scenario", "AGT-002/S-01")]
    [InlineData("성공", OldSid)]
    [InlineData("이름 없음", Helpdesk)]
    [InlineData("일시 실패", Helpdesk)]
    public void Build_NothingRemembered_PutsSidOrKeepsName(string outcome, string value)
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Set(Helpdesk, Answer(outcome));

        var document = rig.Build(GroupRules("v1", Helpdesk));

        Assert.Equal([value], GroupsOf(document.Bytes));
    }

    // Scenario: AGT-002/S-02 배포 때 조회가 실패하면 기억한 SID를 쓴다
    [Theory]
    [Trait("Scenario", "AGT-002/S-02")]
    [InlineData("이름 없음")]
    [InlineData("일시 실패")]
    public void Build_LookupFailsForRememberedNameInOtherCase_UsesRememberedSid(string outcome)
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Resolver.Set(Helpdesk, Answer(outcome));

        var document = rig.Build(GroupRules("v2", @"corp\helpdesk"));

        Assert.Equal([OldSid], GroupsOf(document.Bytes));
    }

    // Scenario: AGT-002/S-03 적용이 확인된 문서에 없는 이름의 기억만 버린다
    [Fact]
    [Trait("Scenario", "AGT-002/S-03")]
    public void Confirm_DocumentWithoutName_ForgetsSidAndFailureCount()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Resolver.Unavailable(Helpdesk);
        rig.Publish(GroupRules("v2"));

        // 적용 보고가 없는 동안에는 기억한 SID를 지킨다. 두 번의 조회는 일시 실패 두 번이다.
        var first = rig.Build(GroupRules("v3", Helpdesk));
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        var second = rig.Build(GroupRules("v3", Helpdesk));
        rig.Confirm();
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        var after = rig.Build(GroupRules("v4", Helpdesk));

        Assert.Equal([OldSid], GroupsOf(first.Bytes));
        Assert.Equal([OldSid], GroupsOf(second.Bytes));
        Assert.Equal([Helpdesk], GroupsOf(after.Bytes));
        // 횟수가 남아 있었다면 이번이 세 번째라 경고가 켜진다.
        Assert.Null(rig.Warning);
    }

    private static Purplex.Agent.Core.Rules.SidLookupResult Answer(string outcome) => outcome switch
    {
        "성공" => ScriptedSidResolver.Resolved(OldSid),
        "이름 없음" => ScriptedSidResolver.Missing,
        _ => ScriptedSidResolver.Down,
    };
}
