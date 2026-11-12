using System.Globalization;
using System.Text.Json;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>정규화 문서에서 읽은 match. 없는 조건은 null이고 opnum은 십진수 글자다.</summary>
public sealed record CanonicalMatch(string? Uuid, string? Opnum, string? Ip, string? Protocol, string? Sid)
{
    public bool IsEmpty => Uuid is null && Opnum is null && Ip is null && Protocol is null && Sid is null;
}

/// <summary>정규화 문서의 규칙 하나. <see cref="Index"/>는 파일 속 0부터 센 위치다.</summary>
public sealed record CanonicalRule(int Index, string Name, bool IsAllow, bool Audit, CanonicalMatch Match)
{
    public string Location => $"rules[{Index}]";
}

/// <summary>정규화 문서 읽기 결과. 읽지 못하면 <see cref="ErrorLocation"/>에 어긋난 자리(예: <c>rules[2].match.opnum</c>)가 있다.</summary>
public sealed record CanonicalRuleSet(IReadOnlyList<CanonicalRule> Rules, string? ErrorLocation)
{
    public bool Readable => ErrorLocation is null;
}

/// <summary>
/// 정규화 문서에서 name·action·audit·match(uuid, opnum, ip, protocol, sid)만 읽는다(BR-2·BR-3).
/// 값을 다시 해석하지 않는다. 정규화가 이미 정리한 모양이라는 약속에 기댄다.
/// </summary>
public static class CanonicalRuleReader
{
    public static CanonicalRuleSet Read(ReadOnlyMemory<byte> document)
    {
        try
        {
            using var parsed = JsonDocument.Parse(document);
            return ReadRules(parsed.RootElement);
        }
        catch (JsonException)
        {
            return Failed("document");
        }
    }

    private static CanonicalRuleSet ReadRules(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("rules", out var rules) || rules.ValueKind != JsonValueKind.Array)
        {
            return Failed("rules");
        }

        var result = new List<CanonicalRule>();
        foreach (var element in rules.EnumerateArray())
        {
            var rule = ReadRule(element, result.Count, out var location);
            if (rule is null)
            {
                return Failed(location);
            }

            result.Add(rule);
        }

        return new CanonicalRuleSet(result, null);
    }

    private static CanonicalRule? ReadRule(JsonElement element, int index, out string location)
    {
        var prefix = $"rules[{index}]";
        location = prefix;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!TryString(element, "name", out var name))
        {
            location = prefix + ".name";
            return null;
        }

        if (!element.TryGetProperty("action", out var action) || action.ValueKind != JsonValueKind.String
            || action.GetString() is not ("allow" or "block"))
        {
            location = prefix + ".action";
            return null;
        }

        var audit = element.TryGetProperty("audit", out var auditElement) ? auditElement : default;
        if (audit.ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.Undefined))
        {
            location = prefix + ".audit";
            return null;
        }

        var match = ReadMatch(element, prefix + ".match", out location);
        return match is null
            ? null
            : new CanonicalRule(index, string.IsNullOrEmpty(name) ? prefix : name, action.GetString() == "allow", audit.ValueKind == JsonValueKind.True, match);
    }

    private static CanonicalMatch? ReadMatch(JsonElement rule, string prefix, out string location)
    {
        location = prefix;
        if (!rule.TryGetProperty("match", out var match) || match.ValueKind == JsonValueKind.Null)
        {
            return new CanonicalMatch(null, null, null, null, null);
        }

        if (match.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var key in new[] { "uuid", "ip", "sid" })
        {
            if (!TryString(match, key, out _))
            {
                location = prefix + "." + key;
                return null;
            }
        }

        string? protocol = null;
        if (!TryString(match, "protocol", out protocol) || (protocol is not (null or "ncacn_ip_tcp" or "ncacn_np" or "ncacn_http" or "ncalrpc" or "remote")))
        {
            location = prefix + ".protocol";
            return null;
        }

        string? opnum = null;
        if (match.TryGetProperty("opnum", out var number) && !TryOpnum(number, out opnum))
        {
            location = prefix + ".opnum";
            return null;
        }

        TryString(match, "uuid", out var uuid);
        TryString(match, "ip", out var ip);
        TryString(match, "sid", out var sid);
        return new CanonicalMatch(uuid, opnum, ip, protocol, sid);
    }

    private static bool TryOpnum(JsonElement number, out string? opnum)
    {
        opnum = null;
        if (number.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (number.ValueKind != JsonValueKind.Number || !number.TryGetUInt32(out var value))
        {
            return false;
        }

        opnum = value.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>키가 없거나 null이면 null로 성공하고, 문자열이 아니면 실패한다.</summary>
    private static bool TryString(JsonElement owner, string key, out string? value)
    {
        value = null;
        if (!owner.TryGetProperty(key, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString();
        return true;
    }

    private static CanonicalRuleSet Failed(string location) => new([], location);
}
