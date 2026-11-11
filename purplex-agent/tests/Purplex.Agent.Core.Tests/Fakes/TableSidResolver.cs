using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>이름과 별칭을 고정 표로 SID로 바꾸는 대역. 표에 없는 값은 결과에서 뺀다(풀지 못한 이름, LDAP-001 BR-63).</summary>
public sealed class TableSidResolver : ISidResolver
{
    private readonly IReadOnlyDictionary<string, string> _table;

    public TableSidResolver(IReadOnlyDictionary<string, string> table)
    {
        _table = table;
    }

    public IReadOnlyDictionary<string, string> Resolve(IReadOnlyList<RuleLookup> lookups) => lookups
        .Where(lookup => _table.ContainsKey(lookup.Value))
        .Select(lookup => lookup.Value)
        .Distinct(StringComparer.Ordinal)
        .ToDictionary(value => value, value => _table[value], StringComparer.Ordinal);
}
