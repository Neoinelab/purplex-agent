using Purplex.Agent.Core.Commands;

namespace Purplex.Agent.Core.Tests.Commands;

public sealed class CommandLineInterpreterTests
{
    // Scenario: AGT-001/S-13 인수로 실행 형태를 정한다
    [Theory]
    [Trait("Scenario", "AGT-001/S-13")]
    [InlineData("", ExecutionKind.Host, 0, null, null)]
    [InlineData("--Agent:LogLevel=Debug", ExecutionKind.Host, 1, null, null)]
    [InlineData("--Agent:LogLevel=Debug --Agent:MetricsPort=0", ExecutionKind.Host, 2, null, null)]
    [InlineData("-h", ExecutionKind.Help, 0, null, null)]
    [InlineData("--help", ExecutionKind.Help, 0, null, null)]
    [InlineData("validate a.json", ExecutionKind.Validate, 0, "a.json", null)]
    [InlineData("validate", ExecutionKind.UsageError, 0, null, null)]
    [InlineData("validate a.json b.json", ExecutionKind.UsageError, 0, null, null)]
    [InlineData("--Agent:LogLevel Debug", ExecutionKind.UsageError, 0, null, null)]
    [InlineData("--Agent:LogLevel=Debug validate a.json", ExecutionKind.UsageError, 0, null, null)]
    [InlineData("Validate a.json", ExecutionKind.UnknownCommand, 0, null, "Validate")]
    [InlineData("bogus", ExecutionKind.UnknownCommand, 0, null, "bogus")]
    public void Interpret_Arguments_ChoosesExecutionForm(
        string commandLine,
        ExecutionKind expectedKind,
        int expectedSettingsArguments,
        string? expectedFile,
        string? expectedUnknownCommand)
    {
        var arguments = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var plan = CommandLineInterpreter.Interpret(arguments);

        Assert.Equal(expectedKind, plan.Kind);
        Assert.Equal(expectedSettingsArguments, plan.SettingsArguments.Count);
        Assert.Equal(expectedFile, plan.FilePath);
        Assert.Equal(expectedUnknownCommand, plan.UnknownCommand);
    }

    // Scenario: AGT-001/S-13 인수로 실행 형태를 정한다
    [Fact]
    [Trait("Scenario", "AGT-001/S-13")]
    public void Interpret_HostArguments_KeepsSettingsArgumentsAsGiven()
    {
        var arguments = new[] { "--Agent:LogLevel=Debug", "--Agent:MetricsPort=0" };

        var plan = CommandLineInterpreter.Interpret(arguments);

        Assert.Equal(arguments, plan.SettingsArguments);
    }
}
