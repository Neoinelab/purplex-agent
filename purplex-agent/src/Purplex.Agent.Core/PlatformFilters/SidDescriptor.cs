namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// sid 조건의 보안 설명자 글자. 적은 SID들에게만 "필터 맞춤" 권한을 주며, ACE가 여러 개면 하나만 맞아도 조건이 맞는다(RPC-007 BR-15).
/// </summary>
public static class SidDescriptor
{
    private const string Header = "O:SYG:SYD:";

    private const string AceStart = "(A;;CC;;;";

    public static string Make(params string[] sids) => Header + string.Concat(sids.Select(sid => AceStart + sid + ")"));

    /// <summary>우리가 만든 모양이면 SID를 ACE 순서대로, 아니면 null. ACE가 없거나 같은 SID가 두 번 나오면 우리 것이 아니다(BR-16).</summary>
    public static IReadOnlyList<string>? SidsOf(string descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!descriptor.StartsWith(Header, StringComparison.Ordinal))
        {
            return null;
        }

        var sids = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var position = Header.Length; position < descriptor.Length;)
        {
            var start = position + AceStart.Length;
            var end = descriptor.IndexOf(')', position);
            if (!descriptor.AsSpan(position).StartsWith(AceStart, StringComparison.Ordinal) || end <= start)
            {
                return null;
            }

            var sid = descriptor[start..end];
            if (!seen.Add(sid))
            {
                return null;
            }

            sids.Add(sid);
            position = end + 1;
        }

        return sids.Count == 0 ? null : sids;
    }
}
