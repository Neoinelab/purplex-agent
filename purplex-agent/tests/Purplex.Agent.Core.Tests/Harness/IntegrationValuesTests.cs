using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Core.Tests.Harness;

// 프로젝트 Purplex.Agent.TestEnvironment가 아직 없으면 컴파일되지 않습니다(구현 단계에서 프로젝트와 참조가 생긴 뒤 통과).
public sealed class IntegrationValuesTests
{
    private const string CollectorVariable = "PURPLEX_IT_COLLECTOR_URL";
    private const string SymbolServerVariable = "PURPLEX_IT_SYMBOLSERVER_URL";

    // Scenario: HAR-002/S-22 값이 없으면 건너뜀 표시로 시작하는 예외가 나온다
    [Theory]
    [Trait("Scenario", "HAR-002/S-22")]
    [InlineData(null)]
    [InlineData("")]
    public void Require_MissingOrEmptyVariable_ThrowsSkipMarkedException(string? state)
    {
        var failure = Capture(CollectorVariable, state, () => IntegrationValues.Require("collector.url"));

        Assert.Equal(
            "[integration-skip] 설정 값이 없습니다: collector.url (PURPLEX_IT_COLLECTOR_URL)",
            failure.Message);
    }

    // Scenario: HAR-002/S-23 값이 있으면 그 값을 돌려준다
    [Fact]
    [Trait("Scenario", "HAR-002/S-23")]
    public void Require_VariableWithValue_ReturnsTheValue()
    {
        var value = Read(SymbolServerVariable, "https://symbols.test", () => IntegrationValues.Require("symbolServer.url"));

        Assert.Equal("https://symbols.test", value);
    }

    private static Exception Capture(string variable, string? state, Func<string> action)
    {
        var before = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, state);
        try
        {
            return Assert.ThrowsAny<Exception>(action);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, before);
        }
    }

    private static string Read(string variable, string state, Func<string> action)
    {
        var before = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, state);
        try
        {
            return action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, before);
        }
    }
}
