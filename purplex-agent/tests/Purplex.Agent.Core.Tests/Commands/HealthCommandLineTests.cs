using Purplex.Agent.Core.Commands;

namespace Purplex.Agent.Core.Tests.Commands;

/// <summary>
/// status·offsets 명령의 해석과 기존 명령의 회귀(HEALTH-001 BR-37, BR-39, BR-42, BR-52).
/// 계약(Core.Commands): <c>ExecutionKind.Status</c>, <c>ExecutionKind.Offsets</c>, <c>ExecutionPlan.SymbolSearchPath</c>(offsets일 때만, 인수가 없으면 기본 심볼 경로).
/// </summary>
public sealed class HealthCommandLineTests
{
    private const string DefaultSymbolPath = @"srv*C:\Symbols*https://msdl.microsoft.com/download/symbols";

    // Scenario: HEALTH-001/S-44 status 뒤에 인수가 더 있으면 잘못된 사용이다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-44")]
    public void Interpret_StatusWithExtraArgument_IsUsageError()
    {
        var plan = CommandLineInterpreter.Interpret(["status", "now"]);

        Assert.Equal(ExecutionKind.UsageError, plan.Kind);
    }

    // 인수는 '|'로 이어 넘긴다. 빈 인수와 공백 인수도 그대로 남는다.
    // Scenario: HEALTH-001/S-49 offsets의 잘못된 사용
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-49")]
    [InlineData(@"offsets|srv*C:\Symbols|extra")]
    [InlineData("offsets|")]
    [InlineData("offsets|   ")]
    public void Interpret_OffsetsWithBadArguments_IsUsageError(string joined)
    {
        var arguments = joined.Split('|');

        var plan = CommandLineInterpreter.Interpret(arguments);

        Assert.Equal(ExecutionKind.UsageError, plan.Kind);
    }

    // Scenario: HEALTH-001/S-57 기존 명령과 새 명령의 해석
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-57")]
    [InlineData("", ExecutionKind.Host, null)]
    [InlineData("--Agent:LogLevel=Debug", ExecutionKind.Host, null)]
    [InlineData("validate a.json", ExecutionKind.Validate, null)]
    [InlineData("injection", ExecutionKind.Injection, null)]
    [InlineData("filters", ExecutionKind.Filters, null)]
    [InlineData("filters remove", ExecutionKind.FiltersRemove, null)]
    [InlineData("--help", ExecutionKind.Help, null)]
    [InlineData("status", ExecutionKind.Status, null)]
    [InlineData("offsets", ExecutionKind.Offsets, DefaultSymbolPath)]
    [InlineData(@"offsets srv*C:\Symbols", ExecutionKind.Offsets, @"srv*C:\Symbols")]
    [InlineData("health", ExecutionKind.UnknownCommand, null)]
    public void Interpret_Arguments_ChoosesPlan(string commandLine, ExecutionKind kind, string? symbolPath)
    {
        var arguments = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var plan = CommandLineInterpreter.Interpret(arguments);

        Assert.Equal(kind, plan.Kind);
        Assert.Equal(symbolPath, plan.SymbolSearchPath);
    }

    // Scenario: HEALTH-001/S-57 기존 명령과 새 명령의 해석
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-57")]
    public void Interpret_ExistingCommands_KeepTheirFields()
    {
        var validate = CommandLineInterpreter.Interpret(["validate", "a.json"]);
        var unknown = CommandLineInterpreter.Interpret(["health"]);
        var host = CommandLineInterpreter.Interpret(["--Agent:LogLevel=Debug"]);

        Assert.Equal("a.json", validate.FilePath);
        Assert.Equal("health", unknown.UnknownCommand);
        Assert.Equal(["--Agent:LogLevel=Debug"], host.SettingsArguments);
    }
}
