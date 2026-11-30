namespace Purplex.Agent.Core.Settings;

/// <summary>Agent 구역에서 모르는 키의 이름을 찾는다. 값은 읽지 않는다(비밀이 로그에 남지 않게).</summary>
internal static class UnknownKeyFinder
{
    public static IReadOnlyList<string> Find(IReadOnlyDictionary<string, string?> values)
    {
        var unknown = new List<string>();
        foreach (var (name, value) in values)
        {
            if (value is not null && IsUnknownAgentKey(name))
            {
                unknown.Add(name);
            }
        }

        unknown.Sort(StringComparer.Ordinal);
        return unknown;
    }

    private static bool IsUnknownAgentKey(string name)
    {
        if (!name.StartsWith(SettingKeys.Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var key = name[SettingKeys.Prefix.Length..];
        return !SettingKeys.All.Contains(key, StringComparer.OrdinalIgnoreCase) && !CollectorListItem.IsAnyItem(name);
    }
}
