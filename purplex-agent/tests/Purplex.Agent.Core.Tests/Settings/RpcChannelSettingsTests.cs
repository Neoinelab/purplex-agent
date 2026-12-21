using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

public sealed class RpcChannelSettingsTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    // Scenario: RPC-001/S-55 설정 파일에 키가 없으면 기본값을 쓴다
    [Theory]
    [Trait("Scenario", "RPC-001/S-55")]
    [InlineData("RpcEventBufferCapacity", 10000)]
    [InlineData("RpcPipeMaxInstances", 128)]
    [InlineData("RpcNativeEventQueueMaxLines", 8192)]
    public void Create_RpcKeyMissing_UsesDefaultWithoutError(string key, int expected)
    {
        var result = Create();

        Assert.Empty(result.Errors);
        var property = typeof(AgentSettings).GetProperty(key);
        Assert.NotNull(property);
        Assert.Equal(expected, property.GetValue(result.Settings));
    }

    // Scenario: RPC-001/S-56 허용 범위 밖의 값은 정해진 문구로 거부한다
    [Theory]
    [Trait("Scenario", "RPC-001/S-56")]
    [InlineData("RpcEventBufferCapacity", "0", "1 이상의 정수")]
    [InlineData("RpcEventBufferCapacity", "abc", "1 이상의 정수")]
    [InlineData("RpcPipeMaxInstances", "0", "1~254")]
    [InlineData("RpcPipeMaxInstances", "255", "1~254")]
    [InlineData("RpcPipeMaxInstances", "abc", "1~254")]
    [InlineData("RpcNativeEventQueueMaxLines", "0", "1 이상의 정수")]
    public void Create_RpcValueOutOfRange_ReportsOneError(string key, string value, string allowed)
    {
        var result = Create((key, value));

        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})", message);
    }
}
