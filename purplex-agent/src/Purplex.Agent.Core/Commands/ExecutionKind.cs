namespace Purplex.Agent.Core.Commands;

/// <summary>명령줄이 가리키는 실행 형태.</summary>
public enum ExecutionKind
{
    Host,
    Help,
    Validate,
    UsageError,
    UnknownCommand,
    Injection,
    Filters,
    FiltersRemove,
    Status,
    Offsets,
    Setup,
    Uninstall,
    SetToken,
    CleanData,
}
