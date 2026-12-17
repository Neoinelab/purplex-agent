using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Hook;

/// <summary>
/// 문서를 만든 원본과 그 안의 그룹 이름→SID(풀지 못했으면 null). 이름은 대소문자를 구분하지 않는다.
/// 다시 보낼 문서는 디스크가 아니라 이 원본으로 만든다(AGT-002 BR-6).
/// </summary>
public sealed record GroupSidUse(RuleFileContent Source, IReadOnlyDictionary<string, string?> Sids)
{
    public IReadOnlySet<string> Users { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}
