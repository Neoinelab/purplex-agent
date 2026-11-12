using Purplex.Agent.Core.Commands;

namespace Purplex.Agent.Core.Tests.Features;

/// <summary>
/// Feature: Core 명령줄 해석기가 filters·filters remove를 스스로 해석한다(RPC-005 BR-48). 해석 판정이 Service에 따로 있으면 안 된다.
/// 계약: <c>ExecutionKind.Filters</c>, <c>ExecutionKind.FiltersRemove</c>. 그 밖의 <c>filters ...</c>는 <c>ExecutionKind.UsageError</c>다.
/// </summary>
public sealed class PlatformFilterCommandLineFeature
{
    // Scenario: RPC-005/S-33 filters는 Windows에 있는 우리 필터만 정해진 형식으로 출력한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-33")]
    public void Interpret_Filters_IsTheFiltersCommand()
    {
        // Given
        // When
        var plan = CommandLineInterpreter.Interpret(["filters"]);
        // Then
        Assert.Equal(ExecutionKind.Filters, plan.Kind);
    }

    // Scenario: RPC-005/S-36 filters remove는 우리 필터와 하위 계층과 공급자를 한 트랜잭션으로 지운다
    [Fact]
    [Trait("Scenario", "RPC-005/S-36")]
    public void Interpret_FiltersRemove_IsTheRemoveCommand()
    {
        // Given
        // When
        var plan = CommandLineInterpreter.Interpret(["filters", "remove"]);
        // Then
        Assert.Equal(ExecutionKind.FiltersRemove, plan.Kind);
    }

    // Scenario: RPC-005/S-38 filters 뒤의 인수가 잘못되면 도움말과 함께 종료 코드 2로 끝낸다
    [Theory]
    [Trait("Scenario", "RPC-005/S-38")]
    [InlineData("filters clear")]
    [InlineData("filters remove now")]
    [InlineData("filters --all")]
    [InlineData("filters --Agent:LogLevel=Debug")]
    public void Interpret_FiltersWithBadArguments_IsUsageError(string commandLine)
    {
        // Given
        var arguments = commandLine.Split(' ');
        // When
        var plan = CommandLineInterpreter.Interpret(arguments);
        // Then
        Assert.Equal(ExecutionKind.UsageError, plan.Kind);
    }
}
