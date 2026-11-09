using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Tests;

public sealed class ProductionProfileTests
{
    // Scenario: LDAP-001/S-93 LDAP 운영 프로필의 이름은 정해진 값과 글자까지 같다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-93")]
    public void LdapProduction_SharedMemoryName_IsExactlyTheDocumentedText()
    {
        Assert.Equal(@"Global\PurplexLdapRules", ChannelProfiles.LdapProduction.Names.MemoryName);
    }

    // Scenario: LDAP-001/S-93 LDAP 운영 프로필의 이름은 정해진 값과 글자까지 같다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-93")]
    public void LdapProduction_ChangeSignalName_IsExactlyTheDocumentedText()
    {
        Assert.Equal(@"Global\PurplexLdapRulesChanged", ChannelProfiles.LdapProduction.Names.ChangeSignalName);
    }

    // Scenario: LDAP-001/S-93 LDAP 운영 프로필의 이름은 정해진 값과 글자까지 같다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-93")]
    public void LdapProduction_EventPipeName_IsExactlyTheDocumentedText()
    {
        Assert.Equal(@"\\.\pipe\PurplexLdapEvents", ChannelProfiles.LdapProduction.Names.PipeName);
    }
}
