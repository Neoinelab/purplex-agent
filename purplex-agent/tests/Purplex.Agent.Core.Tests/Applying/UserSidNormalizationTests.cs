using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.UserSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// LDAP-007 BR-1·BR-2: users 이름 항목 뒤에 SID 항목을 붙이고, 조회에 실패하면 이름만 남기고 경고한다.
/// 실제 Core와 실제 purplex-rules.dll을 조립한다(<see cref="GroupSidRig"/>). 대체하는 것은 계정 조회, 공유 메모리 쓰기, 시계다.
/// </summary>
public sealed class UserSidNormalizationTests
{
    // Scenario: LDAP-007/S-01 이름 항목 뒤에 SID 항목이 붙는다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-01")]
    public void Publish_UserNameResolves_AppendsSidRightAfterTheName()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Alice, AliceSid);

        rig.Publish(UserRules(Alice), ApplyOrigin.PortalDeploy);

        Assert.Equal([Alice, AliceSid], UsersOf(rig.LastWritten.Bytes));
    }

    // Scenario: LDAP-007/S-02 조회에 실패하면 이름만 남고 경고가 나온다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-02")]
    public void Publish_UserNameNotFound_KeepsOnlyTheNameAndWarns()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.NotFound(Ghost);

        rig.Publish(UserRules(Ghost), ApplyOrigin.PortalDeploy);

        Assert.Equal([Ghost], UsersOf(rig.LastWritten.Bytes));
        Assert.Contains(Ghost, rig.Warning, StringComparison.Ordinal);
    }
}
