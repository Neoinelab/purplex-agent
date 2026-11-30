using System.Globalization;

namespace Purplex.Agent.Core.Settings;

/// <summary>"Agent:LdapCollectorUrls:0" 같은 목록 항목 구성 이름을 알아본다(COLL-001 BR-75).</summary>
internal static class CollectorListItem
{
    /// <summary>name이 그 목록 키의 항목이면 번호, 아니면 null. 키 이름은 대소문자를 가리지 않는다.</summary>
    public static int? IndexOf(string name, string listKey)
    {
        var head = SettingKeys.Prefix + listKey + ":";
        if (!name.StartsWith(head, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var rest = name[head.Length..];
        return int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? index : null;
    }

    public static bool IsAnyItem(string name) => SettingKeys.Lists.Any(key => IndexOf(name, key) is not null);
}
