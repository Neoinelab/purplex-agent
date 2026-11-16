using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.Tests.Probing;

public sealed class ProcessRuleAccessTests
{
    private const string SystemSid = "S-1-5-18";
    private const string ServiceSid = "S-1-5-80-0";
    private const string UserSid = "S-1-5-21-100-200-300-1001";

    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Fact]
    [Trait("Scenario", "RPC-002/S-63")]
    public void Classify_SystemUser_DoesNotNeedGroupInformation()
    {
        var result = ProcessRuleAccess.Classify(SystemSid, null);

        Assert.True(result);
    }

    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Theory]
    [Trait("Scenario", "RPC-002/S-63")]
    [InlineData(4U, true)]
    [InlineData(0U, false)]
    [InlineData(16U, false)]
    [InlineData(20U, false)]
    public void Classify_ServiceGroup_MustBeEnabledAndNotDenyOnly(uint attributes, bool expected)
    {
        ProcessTokenGroup[] groups = [new(ServiceSid, attributes)];

        var result = ProcessRuleAccess.Classify(UserSid, groups);

        Assert.Equal(expected, result);
    }

    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Fact]
    [Trait("Scenario", "RPC-002/S-63")]
    public void Classify_OrdinaryUserAndKnownOtherGroups_IsExcluded()
    {
        ProcessTokenGroup[] groups = [new("S-1-5-32-544", 4)];

        var result = ProcessRuleAccess.Classify(UserSid, groups);

        Assert.False(result);
        Assert.False(ProcessRuleAccess.Classify(UserSid, []));
    }

    // Scenario: RPC-002/S-63 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    [Fact]
    [Trait("Scenario", "RPC-002/S-63")]
    public void Classify_UnknownTokenOrGroups_IsUnknown()
    {
        var missingUser = ProcessRuleAccess.Classify(null, [new ProcessTokenGroup(ServiceSid, 4)]);
        var missingGroups = ProcessRuleAccess.Classify(UserSid, null);

        Assert.Null(missingUser);
        Assert.Null(missingGroups);
    }
}
