namespace Purplex.Agent.Core.Commands;

/// <summary>인수 해석 결과. 종류에 해당하는 필드만 채워지고 나머지는 비어 있거나 null이다.</summary>
public sealed record ExecutionPlan
{
    public required ExecutionKind Kind { get; init; }

    public IReadOnlyList<string> SettingsArguments { get; init; } = Array.Empty<string>();

    public string? FilePath { get; init; }

    public string? UnknownCommand { get; init; }

    public static ExecutionPlan Host(IReadOnlyList<string> settingsArguments) =>
        new() { Kind = ExecutionKind.Host, SettingsArguments = settingsArguments };

    public static ExecutionPlan Help() => new() { Kind = ExecutionKind.Help };

    public static ExecutionPlan Validate(string filePath) =>
        new() { Kind = ExecutionKind.Validate, FilePath = filePath };

    public static ExecutionPlan Injection() => new() { Kind = ExecutionKind.Injection };

    public static ExecutionPlan Filters() => new() { Kind = ExecutionKind.Filters };

    public static ExecutionPlan FiltersRemove() => new() { Kind = ExecutionKind.FiltersRemove };

    public static ExecutionPlan UsageError() => new() { Kind = ExecutionKind.UsageError };

    public static ExecutionPlan Unknown(string command) =>
        new() { Kind = ExecutionKind.UnknownCommand, UnknownCommand = command };
}
