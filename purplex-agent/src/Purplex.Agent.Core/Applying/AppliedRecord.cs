namespace Purplex.Agent.Core.Applying;

/// <summary>DLL이 적용을 확인한 문서 한 건. 적용 이력 파일의 항목이 된다.</summary>
public sealed record AppliedRecord(
    ulong Sequence,
    string DocumentHash,
    string RulesetHash,
    int RuleCount,
    string? Version,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset AppliedAt);
