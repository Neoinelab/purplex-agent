using System.Globalization;
using System.Text.Json;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 정규화 문서의 <c>match.opnum</c>을 읽는다(RPC-008 BR-12). 정규화는 값이 하나면 정수, 둘 이상이면 배열로 적으므로 다른 모양은 읽지 않는다.
/// </summary>
internal static class CanonicalOpnumReader
{
    /// <summary>키가 없거나 null이면 <paramref name="opnums"/>가 null인 채 성공한다. 실패하면 <paramref name="location"/>이 어긋난 자리다.</summary>
    public static bool TryRead(JsonElement match, string prefix, out IReadOnlyList<string>? opnums, out string location)
    {
        opnums = null;
        location = prefix + ".opnum";
        if (!match.TryGetProperty("opnum", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (TryNumber(element, out var single))
        {
            opnums = [single];
            return true;
        }

        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() < 2)
        {
            return false;
        }

        var items = new List<string>(element.GetArrayLength());
        foreach (var item in element.EnumerateArray())
        {
            if (!TryNumber(item, out var opnum))
            {
                location = $"{prefix}.opnum[{items.Count}]";
                return false;
            }

            items.Add(opnum);
        }

        opnums = items;
        return true;
    }

    private static bool TryNumber(JsonElement element, out string opnum)
    {
        opnum = string.Empty;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetUInt32(out var value))
        {
            return false;
        }

        opnum = value.ToString(CultureInfo.InvariantCulture);
        return true;
    }
}
