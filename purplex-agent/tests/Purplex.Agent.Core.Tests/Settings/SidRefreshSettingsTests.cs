using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>설정 키 <c>Agent:SidRefreshIntervalSec</c>(AGT-002 4절). 계약: <c>AgentSettings.SidRefreshIntervalSec</c>(int), 기본값 600, 60~3600.</summary>
public sealed class SidRefreshSettingsTests
{
    private const string Key = "SidRefreshIntervalSec";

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
            values[$"Agent:{Key}"] = value;
        }

        return AgentSettingsFactory.Create(values, Context);
    }

    // Scenario: AGT-002/S-18 다시 조회 주기의 기본값은 600초다
    [Theory]
    [Trait("Scenario", "AGT-002/S-18")]
    [InlineData(null, 600)]
    [InlineData("60", 60)]
    [InlineData("3600", 3600)]
    public void Create_AcceptedValue_IsRead(string? value, int expected)
    {
        var result = Create(value);

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Settings?.SidRefreshIntervalSec);
    }

    // Scenario: AGT-002/S-18 다시 조회 주기의 기본값은 600초다
    [Theory]
    [Trait("Scenario", "AGT-002/S-18")]
    [InlineData("59")]
    [InlineData("3601")]
    public void Create_OutOfRange_ReportsOneError(string value)
    {
        var result = Create(value);

        Assert.Equal($"설정 오류: Agent:{Key} 값 '{value}'이(가) 올바르지 않습니다 (허용: 60~3600)", Assert.Single(result.Errors));
    }
}
