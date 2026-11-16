using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>설정 키 Agent:DllCounterReportIntervalSec(기본 30, 허용 1~3600)의 읽기와 오류 문구(LDAP-005 BR-1~BR-3).</summary>
public sealed class DllCounterReportIntervalSettingsTests
{
    private const string Key = "Agent:DllCounterReportIntervalSec";

    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult CreateWith(string value) =>
        AgentSettingsFactory.Create(new Dictionary<string, string?> { [Key] = value }, Context);

    // Scenario: LDAP-005/S-01 설정 키가 없으면 보고 주기는 30초이다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-01")]
    public void Create_KeyMissing_UsesThirtySecondsWithoutError()
    {
        var result = AgentSettingsFactory.Create(new Dictionary<string, string?>(), Context);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
        Assert.Equal(30, result.Settings.DllCounterReportIntervalSec);
    }

    // Scenario: LDAP-005/S-02 1부터 3600까지의 정수는 그대로 보고 주기가 된다
    [Theory]
    [Trait("Scenario", "LDAP-005/S-02")]
    [InlineData("1", 1)]
    [InlineData("10", 10)]
    [InlineData("30", 30)]
    [InlineData("3600", 3600)]
    public void Create_IntegerInAllowedRange_UsesTheValue(string value, int seconds)
    {
        var result = CreateWith(value);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
        Assert.Equal(seconds, result.Settings.DllCounterReportIntervalSec);
    }

    // Scenario: LDAP-005/S-03 범위 밖이거나 정수가 아닌 값은 기존 키와 같은 설정 오류가 된다
    [Theory]
    [Trait("Scenario", "LDAP-005/S-03")]
    [InlineData("0")]
    [InlineData("3601")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("10.5")]
    public void Create_ValueOutOfRangeOrNotAnInteger_ReportsOneSettingsErrorAndNoSettings(string value)
    {
        var result = CreateWith(value);

        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:DllCounterReportIntervalSec 값 '{value}'이(가) 올바르지 않습니다 (허용: 1~3600)", message);
        Assert.Null(result.Settings);
    }
}
