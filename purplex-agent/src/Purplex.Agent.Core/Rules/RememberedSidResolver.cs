namespace Purplex.Agent.Core.Rules;

/// <summary>기억한 SID만 답한다. 재시도에서 실패 중이 아닌 이름까지 다시 묻지 않기 위해서다(AGT-002 BR-14).</summary>
internal sealed class RememberedSidResolver : ISidResolver
{
    private readonly GroupSidMemory _memory;

    public RememberedSidResolver(GroupSidMemory memory)
    {
        _memory = memory;
    }

    public SidLookupResult Resolve(RuleLookup lookup) =>
        lookup.Kind == RuleLookupKind.UserName ? _memory.UserResult(lookup.Value)
            : _memory.OrRemembered(lookup.Value, new SidLookupResult(SidLookupStatus.TransientFailure, null));
}
