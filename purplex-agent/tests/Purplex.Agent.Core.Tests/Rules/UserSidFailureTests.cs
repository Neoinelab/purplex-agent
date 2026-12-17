using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Rules;

public sealed class UserSidFailureTests
{
    // Scenario: LDAP-009/S-04 사용자 조회 실패는 이전 SID로 성공 처리하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-04")]
    public void Resolve_UserFailsAfterSuccess_ReturnsFailureWhileGroupKeepsPreviousSid()
    {
        const string name = @"CORP\alice";
        const string sid = "S-1-5-21-1-2-3-1105";
        var resolver = new ScriptedSidResolver();
        var log = new ListAgentLog();
        var memory = new GroupSidMemory(resolver, new GroupSidMemoryOptions
        {
            Reasons = new StatusReasons(log), Log = log, Clock = TimeProvider.System,
        });
        resolver.Found(name, sid);
        Assert.Equal(sid, memory.Resolve(new RuleLookup(RuleLookupKind.UserName, name)).Sid);
        resolver.NotFound(name);

        var user = memory.Resolve(new RuleLookup(RuleLookupKind.UserName, name));
        var group = memory.Resolve(new RuleLookup(RuleLookupKind.AccountName, name));

        Assert.Null(user.Sid);
        Assert.Equal(SidLookupStatus.NameNotFound, user.Status);
        Assert.Equal(sid, group.Sid);
        Assert.Null(memory.Peek.Resolve(new RuleLookup(RuleLookupKind.UserName, name)).Sid);
    }
}
