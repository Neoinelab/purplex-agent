namespace Purplex.Agent.Core.Rules;

/// <summary>정규화 결과. 거부면 <see cref="CanonicalBytes"/>는 비고 <see cref="Hash"/>는 0이다.</summary>
public sealed record RuleNormalizationResult(bool Accepted, IReadOnlyList<string> Errors)
{
    public bool UserSidFailure { get; init; }

    public bool UserSidNameNotFound { get; init; }
    /// <summary>수락된 문서의 경고.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>머리말 요약.</summary>
    public RuleSummary Summary { get; init; } = RuleSummary.Empty;

    /// <summary>이름 조회 목록.</summary>
    public IReadOnlyList<RuleLookup> Lookups { get; init; } = [];

    /// <summary>정규화에 넘긴 이름→SID 표. <see cref="RuleNormalizationPipeline"/>이 채운다.</summary>
    public IReadOnlyDictionary<string, string> SidTable { get; init; } = new Dictionary<string, string>();

    /// <summary>정규화된 문서 바이트.</summary>
    public ReadOnlyMemory<byte> CanonicalBytes { get; init; }

    /// <summary>정규화 바이트의 해시.</summary>
    public ulong Hash { get; init; }
}
