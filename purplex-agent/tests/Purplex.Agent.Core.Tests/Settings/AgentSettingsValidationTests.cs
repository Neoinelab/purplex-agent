using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

public sealed class AgentSettingsValidationTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    // Scenario: AGT-001/S-22 잘못된 값은 정해진 메시지의 설정 오류다
    [Theory]
    [Trait("Scenario", "AGT-001/S-22")]
    [InlineData("ProtectionMode", "All", "Ldap, Rpc, Both")]
    [InlineData("LogLevel", "Verbose", "Debug, Information, Warning, Error")]
    [InlineData("MetricsPort", "70000", "0~65535")]
    [InlineData("MetricsPort", "-1", "0~65535")]
    [InlineData("LogPath", @"logs\a.log", "절대 경로")]
    [InlineData("LdapRulesPath", "rules.json", "절대 경로")]
    [InlineData("AgentId", " ", "auto 또는 비어 있지 않은 이름")]
    public void Create_InvalidValue_ReportsOneSettingsError(string key, string value, string allowed)
    {
        var values = new Dictionary<string, string?> { [$"Agent:{key}"] = value };

        var result = AgentSettingsFactory.Create(values, Context);

        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})", message);
    }

    // Scenario: AGT-001/S-22 잘못된 값은 정해진 메시지의 설정 오류다
    [Theory]
    [Trait("Scenario", "AGT-001/S-22")]
    [InlineData("0")]
    [InlineData("65535")]
    public void Create_MetricsPortAtRangeEdges_IsAccepted(string port)
    {
        var values = new Dictionary<string, string?> { ["Agent:MetricsPort"] = port };

        var result = AgentSettingsFactory.Create(values, Context);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
    }

    // Scenario: AGT-001/S-22 잘못된 값은 정해진 메시지의 설정 오류다
    [Fact]
    [Trait("Scenario", "AGT-001/S-22")]
    public void Create_EnumValuesInOtherCase_AreAcceptedAndNormalized()
    {
        var values = new Dictionary<string, string?>
        {
            ["Agent:ProtectionMode"] = "ldap",
            ["Agent:LogLevel"] = "ERROR",
        };

        var result = AgentSettingsFactory.Create(values, Context);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
        Assert.Equal(ProtectionMode.Ldap, result.Settings.ProtectionMode);
        Assert.Equal(AgentLogLevel.Error, result.Settings.LogLevel);
    }
}
