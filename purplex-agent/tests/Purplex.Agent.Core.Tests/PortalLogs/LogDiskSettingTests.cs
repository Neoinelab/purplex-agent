using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>설정 키 LogDiskThresholdPercent(PORTAL-003 BR-17).</summary>
public sealed class LogDiskSettingTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(string? value)
    {
        var values = new Dictionary<string, string?>();
        if (value is not null)
        {
            values["Agent:LogDiskThresholdPercent"] = value;
        }

        return AgentSettingsFactory.Create(values, Context);
    }

    // Scenario: PORTAL-003/S-12 LogDiskThresholdPercent의 기본값은 95이고 허용 밖이면 설정 오류이다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-12")]
    [InlineData(null, 95)]
    [InlineData("1", 1)]
    [InlineData("100", 100)]
    public void Create_AllowedOrMissingValue_HasNoErrorAndKeepsValue(string? value, int expected)
    {
        var result = Create(value);

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Settings!.LogDiskThresholdPercent);
    }

    // Scenario: PORTAL-003/S-12 LogDiskThresholdPercent의 기본값은 95이고 허용 밖이면 설정 오류이다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-12")]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("abc")]
    public void Create_ValueOutOfRange_ReportsOneError(string value)
    {
        var result = Create(value);

        Assert.Null(result.Settings);
        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:LogDiskThresholdPercent 값 '{value}'이(가) 올바르지 않습니다 (허용: 1~100)", message);
    }
}
