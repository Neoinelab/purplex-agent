using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class UserSidUpdateFeature
{
    // Scenario: LDAP-009/S-08 사용자 변환 실패는 기존 집행 정책을 유지하고 조회에 보고한다
    [Theory]
    [Trait("Scenario", "LDAP-009/S-08")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Push_OneUserUnresolved_KeepsPolicyAndReportsFailureUntilRetryIsConfirmed(bool existingFile)
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(@"CORP\alice", "S-1-5-21-1-2-3-1105");
        resolver.Unavailable(@"CORP\missing");
        using var rig = new PortalRulesRig(new PortalRulesOptions
        {
            LdapFile = existingFile ? PortalRuleSamples.L0 : null, SidResolver = resolver,
        });
        await rig.StartAsync();
        var tracker = rig.Get<ApplyTracker>();
        var previous = tracker.LastApplied;
        var writes = rig.Ldap.Writes.Count;
        const string candidate = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"block","match":{"users":["CORP\\alice","CORP\\missing"]}}]}""";

        rig.PushLdap(candidate);

        Assert.True(rig.WaitForResponses("ldap_config_push", 1));
        Assert.Equal(writes, rig.Ldap.Writes.Count);
        if (existingFile) { Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes()); }
        else { Assert.False(File.Exists(rig.LdapPath)); }
        Assert.False(File.Exists(rig.LdapPath + ".bak"));
        Assert.Same(previous, tracker.LastApplied);
        rig.Send(PortalRuleSamples.Pull("ldap"));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 1));
        var failed = PortalProbe.Payload(rig.Sent("ldap_config_pull")[0]);
        Assert.False(failed.GetProperty("ruleUpdated").GetBoolean());
        Assert.Contains("rules[0].match.users[1]", failed.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Contains(@"CORP\missing", failed.GetProperty("message").GetString(), StringComparison.Ordinal);

        resolver.Found(@"CORP\missing", "S-1-5-21-1-2-3-1106");
        rig.Send(PortalRuleSamples.Pull("ldap"));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 2));
        Assert.False(PortalProbe.Payload(rig.Sent("ldap_config_pull")[1]).GetProperty("ruleUpdated").GetBoolean());
        rig.Advance(30);
        Assert.True(PortalRig.WaitUntil(() => tracker.Pending is not null));
        Assert.Same(previous, tracker.LastApplied);
        rig.Dll.ConfirmPending();
        rig.Send(PortalRuleSamples.Pull("ldap"));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 3));
        Assert.True(PortalProbe.Payload(rig.Sent("ldap_config_pull")[2]).GetProperty("ruleUpdated").GetBoolean());
        Assert.NotSame(previous, tracker.LastApplied);
    }
}
