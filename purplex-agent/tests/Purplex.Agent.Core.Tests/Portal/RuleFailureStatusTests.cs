using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>규칙 갱신 실패는 warn, 주입 실패는 fail이다(PORTAL-004 BR-53).</summary>
public sealed class RuleFailureStatusTests
{
    // Scenario: PORTAL-004/S-57 규칙 갱신 실패만 있으면 warn이고 message에 규칙 갱신 실패를 붙인다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-57")]
    [InlineData("LDAP rules not applied by hook: DLL이 거부함")]
    [InlineData("RPC rules not applied by hook: 해시 불일치")]
    [InlineData("LDAP rules file invalid: 빈 규칙으로 시작했습니다")]
    [InlineData("RPC rules file invalid: .bak 규칙으로 시작했습니다")]
    [InlineData("RPC platform filters not applied: Windows 필터를 지우지 못했습니다")]
    [InlineData("RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다")]
    [InlineData("LDAP rule config not updated: no_response")]
    public void From_RuleUpdateFailure_IsWarnWithLabel(string reason)
    {
        var line = HealthStatusLine.From([reason]);

        Assert.Equal("warn", line.Status);
        Assert.Equal("규칙 갱신 실패: " + reason, line.Message);
    }

    // Scenario: PORTAL-004/S-58 주입 실패나 시작 실패가 있으면 fail이고 규칙 갱신 실패 표시는 그 사유에 붙지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-58")]
    [InlineData("DLL not injected into LSASS: 실패")]
    [InlineData("RPC protection not injected: spoolsv.exe(1)")]
    [InlineData("RPC rules not applied by hook: 시작 경로 오류 (IOException)")]
    [InlineData("RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다")]
    [InlineData("LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다")]
    public void From_ProtectionFailure_StaysFail(string reason)
    {
        var line = HealthStatusLine.From([reason, "LDAP rules not applied by hook: DLL이 거부함"]);

        Assert.Equal("fail", line.Status);
        Assert.Equal(reason + "; 규칙 갱신 실패: LDAP rules not applied by hook: DLL이 거부함", line.Message);
    }
}
