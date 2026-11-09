namespace Purplex.Agent.Core.Rules;

/// <summary>계정 이름과 SDDL 별칭을 SID로 푸는 포트(BR-63). 풀지 못한 이름은 결과에서 뺀다.</summary>
public interface ISidResolver
{
    IReadOnlyDictionary<string, string> Resolve(IReadOnlyList<RuleLookup> lookups);
}
