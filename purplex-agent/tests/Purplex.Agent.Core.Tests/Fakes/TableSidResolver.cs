using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>이름과 별칭을 고정 표로 SID로 바꾸는 대역. 표에 없는 값은 "이름 없음"이다(AGT-002 BR-1).</summary>
public sealed class TableSidResolver : ISidResolver
{
    private readonly IReadOnlyDictionary<string, string> _table;

    public TableSidResolver(IReadOnlyDictionary<string, string> table)
    {
        _table = table;
    }

    public SidLookupResult Resolve(RuleLookup lookup) => _table.TryGetValue(lookup.Value, out var sid)
        ? new SidLookupResult(SidLookupStatus.Resolved, sid)
        : new SidLookupResult(SidLookupStatus.NameNotFound, null);
}
