namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 문서 판정. 문자열은 DLL이 만든 것을 바꾸지 않고 옮긴다.</summary>
public sealed record RuleValidationResult(bool Accepted, IReadOnlyList<string> Errors)
{
    // 기존 생성 지점(Accepted, Errors만 지정)이 깨지지 않도록 init 기본값으로 둔다.
    /// <summary>수락된 문서의 경고.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>머리말 요약(거부면 비어 있음).</summary>
    public RuleSummary Summary { get; init; } = RuleSummary.Empty;

    /// <summary>이름 조회 목록(거부면 비어 있음).</summary>
    public IReadOnlyList<RuleLookup> Lookups { get; init; } = [];
}
