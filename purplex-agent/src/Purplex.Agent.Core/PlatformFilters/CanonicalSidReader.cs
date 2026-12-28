using System.Text.Json;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 정규화 문서의 <c>match.sid</c>를 읽는다(RPC-007 BR-14). 정규화는 SID가 하나면 문자열, 둘 이상이면 배열로 적으므로 다른 모양은 읽지 않는다.
/// </summary>
internal static class CanonicalSidReader
{
    /// <summary>키가 없거나 null이면 <paramref name="sids"/>가 null인 채 성공한다. 실패하면 <paramref name="location"/>이 어긋난 자리다.</summary>
    public static bool TryRead(JsonElement match, string prefix, out IReadOnlyList<string>? sids, out string location)
    {
        sids = null;
        location = prefix + ".sid";
        if (!match.TryGetProperty("sid", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            sids = [element.GetString()!];
            return true;
        }

        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() < 2)
        {
            return false;
        }

        var items = new List<string>(element.GetArrayLength());
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                location = $"{prefix}.sid[{items.Count}]";
                return false;
            }

            items.Add(item.GetString()!);
        }

        sids = items;
        return true;
    }
}
