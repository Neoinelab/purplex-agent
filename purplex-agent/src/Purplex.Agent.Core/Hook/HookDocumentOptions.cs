namespace Purplex.Agent.Core.Hook;

public sealed record HookDocumentOptions
{
    public required IHookOffsetsSource Offsets { get; init; }

    public required string ProgramDataDirectory { get; init; }
}
