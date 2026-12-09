using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Applying;

/// <summary>두 문서를 견줘 SID가 바뀐 그룹마다 로그 L1 한 줄을 만든다(AGT-002 BR-7).</summary>
internal static class GroupSidChanges
{
    public static IReadOnlyList<string> Lines(HookDocument before, HookDocument after)
    {
        var lines = new List<string>();
        foreach (var (name, sid) in after.Groups?.Sids ?? new Dictionary<string, string?>())
        {
            var previous = before.Groups?.Sids.GetValueOrDefault(name);
            if (sid is not null && sid != previous)
            {
                lines.Add(GroupSidTexts.Changed(name, previous, sid));
            }
        }

        return lines;
    }
}
