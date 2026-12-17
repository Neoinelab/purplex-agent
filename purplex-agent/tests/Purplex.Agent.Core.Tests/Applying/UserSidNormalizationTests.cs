using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.UserSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// LDAP-009: users는 SID만 전달하고, 변환 실패는 문서 전체를 거부한다.
/// 실제 Core와 실제 purplex-rules.dll을 조립한다(<see cref="GroupSidRig"/>). 대체하는 것은 계정 조회, 공유 메모리 쓰기, 시계다.
/// </summary>
public sealed class UserSidNormalizationTests
{
    // Scenario: LDAP-007/S-01 이름 항목은 SID로 바뀐다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-01")]
    public void Publish_UserNameResolves_ReplacesNameWithSid()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Alice, AliceSid);

        rig.Publish(UserRules(Alice), ApplyOrigin.PortalDeploy);

        Assert.Equal([AliceSid], UsersOf(rig.LastWritten.Bytes));
    }

    // Scenario: LDAP-007/S-02 조회에 실패하면 문서 전체 갱신을 거부한다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-02")]
    public void Publish_UserNameNotFound_RejectsWholeDocument()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.NotFound(Ghost);

        var result = rig.Factory.Create(new Purplex.Agent.Core.Rules.RuleFileContent(
            System.Text.Encoding.UTF8.GetBytes(UserRules(Ghost)), DateTimeOffset.UnixEpoch));

        Assert.Null(result.Document);
        Assert.True(result.UserSidFailure);
        Assert.Contains(result.Errors, error => error.Contains(Ghost, StringComparison.Ordinal));
        Assert.Equal(0, rig.Writes);
    }
}
