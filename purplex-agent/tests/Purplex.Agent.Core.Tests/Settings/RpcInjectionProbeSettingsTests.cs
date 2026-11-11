using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>설정 키 <c>Agent:RpcInjectionProbeIntervalSec</c>(RPC-002 BR-32). 계약: <c>AgentSettings.RpcInjectionProbeIntervalSec</c>(int), 기본값 60, 86400 이하의 정수만 받는다.</summary>
public sealed class RpcInjectionProbeSettingsTests
{
    private const string Key = "RpcInjectionProbeIntervalSec";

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

    // Scenario: RPC-002/S-42 주기 값 읽기
    [Theory]
    [Trait("Scenario", "RPC-002/S-42")]
    [InlineData(null, 60)]
    [InlineData("0", 0)]
    [InlineData("-1", -1)]
    [InlineData("120", 120)]
    [InlineData("86400", 86400)]
    public void Create_AcceptedValue_IsReadAsInteger(string? value, int expected)
    {
        var result = Create(value);

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Settings?.RpcInjectionProbeIntervalSec);
    }

    // Scenario: RPC-002/S-42 주기 값 읽기
    [Theory]
    [Trait("Scenario", "RPC-002/S-42")]
    [InlineData("86401")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("")]
    public void Create_RejectedValue_ReportsOneError(string value)
    {
        var result = Create(value);

        var message = Assert.Single(result.Errors);
        Assert.Equal(
            $"설정 오류: Agent:{Key} 값 '{value}'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수, 0 이하면 끔)",
            message);
    }
}
