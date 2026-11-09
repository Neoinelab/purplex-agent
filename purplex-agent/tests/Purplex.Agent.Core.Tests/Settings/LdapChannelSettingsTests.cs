using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

public sealed class LdapChannelSettingsTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    // Scenario: LDAP-001/S-72 설정 키의 기본값
    [Theory]
    [Trait("Scenario", "LDAP-001/S-72")]
    [InlineData("PipeEventBufferCapacity", 8192)]
    [InlineData("MaxQueueItems", 100000)]
    [InlineData("MaxEventsPerSecond", 0)]
    [InlineData("NativeEventQueueMaxLines", 65536)]
    [InlineData("RuleCheckIntervalSec", 1)]
    [InlineData("LdapRuleApplyTimeoutSec", 10)]
    public void Create_KeyMissing_UsesDefault(string key, int expected)
    {
        var result = Create();

        Assert.Empty(result.Errors);
        var property = typeof(AgentSettings).GetProperty(key);
        Assert.NotNull(property);
        Assert.Equal(expected, property.GetValue(result.Settings));
    }

    // Scenario: LDAP-001/S-73 범위 밖 값은 정해진 문구로 거부한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-73")]
    [InlineData("PipeEventBufferCapacity", "0", "1 이상의 정수")]
    [InlineData("MaxQueueItems", "0", "1 이상의 정수")]
    [InlineData("MaxEventsPerSecond", "-1", "0 이상의 정수")]
    [InlineData("NativeEventQueueMaxLines", "0", "1 이상의 정수")]
    [InlineData("RuleCheckIntervalSec", "0", "1 이상의 정수")]
    public void Create_OutOfRangeValue_ReportsOneSettingsError(string key, string value, string allowed)
    {
        var result = Create((key, value));

        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})", message);
    }

    // Scenario: LDAP-001/S-74 보고 대기 시간은 확인 주기보다 커야 한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-74")]
    public void Create_TimeoutGreaterThanInterval_IsAccepted()
    {
        var result = Create(("RuleCheckIntervalSec", "5"), ("LdapRuleApplyTimeoutSec", "6"));

        Assert.Empty(result.Errors);
        Assert.Equal(6, result.Settings!.LdapRuleApplyTimeoutSec);
    }

    // Scenario: LDAP-001/S-74 보고 대기 시간은 확인 주기보다 커야 한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-74")]
    public void Create_TimeoutEqualToInterval_ReportsRelationError()
    {
        var result = Create(("RuleCheckIntervalSec", "5"), ("LdapRuleApplyTimeoutSec", "5"));

        var message = Assert.Single(result.Errors);
        Assert.Equal("설정 오류: Agent:LdapRuleApplyTimeoutSec 값 '5'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec(5)보다 큰 정수)", message);
    }

    // Scenario: LDAP-001/S-74 보고 대기 시간은 확인 주기보다 커야 한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-74")]
    [InlineData("5")]
    [InlineData("10")]
    public void Create_TimeoutNotANumber_ReportsOneErrorWithoutIntervalNumber(string interval)
    {
        var result = Create(("RuleCheckIntervalSec", interval), ("LdapRuleApplyTimeoutSec", "abc"));

        var message = Assert.Single(result.Errors);
        Assert.Equal("설정 오류: Agent:LdapRuleApplyTimeoutSec 값 'abc'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec보다 큰 정수)", message);
    }

    // Scenario: LDAP-001/S-74 보고 대기 시간은 확인 주기보다 커야 한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-74")]
    public void Create_NegativeTimeout_ReportsOneRelationError()
    {
        var result = Create(("RuleCheckIntervalSec", "5"), ("LdapRuleApplyTimeoutSec", "-1"));

        var message = Assert.Single(result.Errors);
        Assert.Equal("설정 오류: Agent:LdapRuleApplyTimeoutSec 값 '-1'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec(5)보다 큰 정수)", message);
    }
}
