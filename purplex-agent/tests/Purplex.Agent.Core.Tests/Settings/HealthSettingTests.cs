using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>판정 주기 설정 키(HEALTH-001 BR-4). 계약(Core.Settings): <c>SettingKeys.HealthCheckIntervalSec</c>, <c>AgentSettings.HealthCheckIntervalSec</c>(int).</summary>
public sealed class HealthSettingTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent",
        ProgramFilesDirectory = @"C:\Program Files\PurpleXAgent",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    // Scenario: HEALTH-001/S-04 판정 주기 값을 받는다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-04")]
    [InlineData(null, 30)]
    [InlineData("1", 1)]
    [InlineData("3600", 3600)]
    public void Create_IntervalWithinRange_UsesValueOrDefault(string? value, int seconds)
    {
        var result = value is null ? Create() : Create(("HealthCheckIntervalSec", value));

        Assert.Empty(result.Errors);
        Assert.Equal(seconds, result.Settings!.HealthCheckIntervalSec);
    }

    // Scenario: HEALTH-001/S-05 허용 밖의 판정 주기는 설정 오류다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-05")]
    [InlineData("0")]
    [InlineData("3601")]
    [InlineData("-5")]
    [InlineData("abc")]
    public void Create_IntervalOutOfRange_ReportsSpecError(string value)
    {
        var result = Create(("HealthCheckIntervalSec", value));

        Assert.Null(result.Settings);
        Assert.Equal([$"설정 오류: Agent:HealthCheckIntervalSec 값 '{value}'이(가) 올바르지 않습니다 (허용: 1~3600)"], result.Errors);
    }
}
