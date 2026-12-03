using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>보관·압축 기간 키(LOG-001 BR-1). 계약(Core.Settings): <c>AgentSettings.LogRetentionDays</c>·<c>LogCompressAfterDays</c>(int), 키 이름은 같은 이름.</summary>
public sealed class LogRetentionSettingTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent",
        ProgramFilesDirectory = @"C:\Program Files\PurpleXAgent",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    // Scenario: LOG-001/S-01 보관·압축 기간 키의 기본값과 허용 범위를 확인한다
    [Theory]
    [Trait("Scenario", "LOG-001/S-01")]
    [InlineData("LogRetentionDays", null, 30, null)]
    [InlineData("LogCompressAfterDays", null, 7, null)]
    [InlineData("LogRetentionDays", "1", 1, null)]
    [InlineData("LogRetentionDays", "3650", 3650, null)]
    [InlineData("LogRetentionDays", "0", 0, "설정 오류: Agent:LogRetentionDays 값 '0'이(가) 올바르지 않습니다 (허용: 1~3650)")]
    [InlineData("LogRetentionDays", "3651", 0, "설정 오류: Agent:LogRetentionDays 값 '3651'이(가) 올바르지 않습니다 (허용: 1~3650)")]
    [InlineData("LogCompressAfterDays", "-1", 0, "설정 오류: Agent:LogCompressAfterDays 값 '-1'이(가) 올바르지 않습니다 (허용: 1~3650)")]
    [InlineData("LogCompressAfterDays", "7.5", 0, "설정 오류: Agent:LogCompressAfterDays 값 '7.5'이(가) 올바르지 않습니다 (허용: 1~3650)")]
    public void Create_RetentionKeys_UseDefaultOrReportSpecError(string key, string? value, int expected, string? error)
    {
        var result = value is null ? Create() : Create((key, value));

        if (error is not null)
        {
            Assert.Null(result.Settings);
            Assert.Equal([error], result.Errors);
            return;
        }

        Assert.Empty(result.Errors);
        var actual = key == "LogRetentionDays" ? result.Settings!.LogRetentionDays : result.Settings!.LogCompressAfterDays;
        Assert.Equal(expected, actual);
    }

    // Scenario: LOG-001/S-02 두 키는 더 이상 모르는 키로 다루지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-02")]
    public void Create_BothKeys_AreKnownAndRead()
    {
        var result = Create(("LogRetentionDays", "60"), ("LogCompressAfterDays", "14"));

        Assert.Empty(result.Errors);
        Assert.Empty(result.UnknownKeys);
        Assert.Equal((60, 14), (result.Settings!.LogRetentionDays, result.Settings.LogCompressAfterDays));
    }
}
