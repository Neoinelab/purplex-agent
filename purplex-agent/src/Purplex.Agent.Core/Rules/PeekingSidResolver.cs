namespace Purplex.Agent.Core.Rules;

/// <summary>검증과 포털 조회용. OS에 묻고 실패하면 기억한 SID를 쓰되 아무것도 바꾸지 않는다(AGT-002 BR-21).</summary>
internal sealed class PeekingSidResolver : ISidResolver
{
    private readonly GroupSidMemory _memory;
    private readonly ISidResolver _resolver;

    public PeekingSidResolver(GroupSidMemory memory, ISidResolver resolver)
    {
        _memory = memory;
        _resolver = resolver;
    }

    public SidLookupResult Resolve(RuleLookup lookup)
    {
        var result = _resolver.Resolve(lookup);
        return lookup.Kind == RuleLookupKind.AccountName ? _memory.OrRemembered(lookup.Value, result) : result;
    }
}
