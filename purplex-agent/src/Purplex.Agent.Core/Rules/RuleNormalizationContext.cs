namespace Purplex.Agent.Core.Rules;

/// <summary>정규화 때 DLL에 넘기는 바깥 사실. 시각과 SID 표는 에이전트만 알기 때문이다.</summary>
public sealed record RuleNormalizationContext(DateTimeOffset DefaultUpdatedAt, IReadOnlyDictionary<string, string> SidTable)
{
    /// <summary>UTC Unix 초. 1초 미만은 과거 쪽으로 내린다.</summary>
    public long DefaultUpdatedAtUnixSeconds => DefaultUpdatedAt.ToUnixTimeSeconds();
}
