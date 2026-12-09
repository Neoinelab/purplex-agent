using System.Text;
using System.Text.Json;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>AGT-002 시나리오의 예 값과 그룹 조건이 든 LDAP 규칙 문서. 문서는 purplex-rules.dll 검증을 통과한다. Service.Tests도 링크해서 쓴다.</summary>
public static class GroupSidSamples
{
    public const string Helpdesk = @"CORP\Helpdesk";
    public const string OldSid = "S-1-5-21-1-2-3-1105";
    public const string NewSid = "S-1-5-21-1-2-3-1190";

    private const string FailurePrefix = "그룹 SID";

    public static string Warning(string names) => "LDAP group SID not resolved: " + names;

    public static string ChangedLog(string name, string before, string after) =>
        $"그룹 SID가 바뀌어 LDAP 규칙을 다시 보냅니다: {name} {before} -> {after}";

    public static string FailedLog(string name, string cause) => $"그룹 SID를 조회하지 못했습니다: {name} ({cause})";

    public static string WarnedLog(string name) => $"그룹 SID 조회 실패를 상태에 경고로 올립니다: {name}";

    public static string RecoveredLog(string name) => $"그룹 SID 조회가 다시 성공했습니다: {name}";

    /// <summary>이 스펙이 정한 로그(L1~L4)만 고른다.</summary>
    public static IReadOnlyList<string> GroupSidLines(IEnumerable<string> lines) =>
        lines.Where(line => line.StartsWith(FailurePrefix, StringComparison.Ordinal)).ToList();

    /// <summary>except.groups에 <paramref name="groups"/>를 둔 규칙 하나짜리 문서. 그룹이 없으면 except 자체가 없다.</summary>
    public static string GroupRules(string name, params string[] groups)
    {
        var rule = new Dictionary<string, object>
        {
            ["name"] = name,
            ["action"] = "block",
            ["match"] = new Dictionary<string, object> { ["operations"] = new[] { "search" }, ["attributes"] = new[] { "unicodePwd" } },
        };
        if (groups.Length > 0)
        {
            rule["except"] = new Dictionary<string, object> { ["groups"] = groups };
        }

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["apiVersion"] = "purplex/v1",
            ["kind"] = "LdapRuleSet",
            ["rules"] = new[] { rule },
        });
    }

    /// <summary>후킹 설정 문서 첫 규칙의 except.groups 값.</summary>
    public static string[] GroupsOf(ReadOnlyMemory<byte> hookDocument)
    {
        using var document = JsonDocument.Parse(hookDocument);
        var rule = document.RootElement.GetProperty("ruleSet").GetProperty("rules")[0];
        return rule.TryGetProperty("except", out var except)
            ? except.GetProperty("groups").EnumerateArray().Select(group => group.GetString()!).ToArray()
            : [];
    }

    public static string RuleNameOf(ReadOnlyMemory<byte> hookDocument)
    {
        using var document = JsonDocument.Parse(hookDocument);
        return document.RootElement.GetProperty("ruleSet").GetProperty("rules")[0].GetProperty("name").GetString()!;
    }

    public static string TextOf(ReadOnlyMemory<byte> hookDocument) => Encoding.UTF8.GetString(hookDocument.Span);
}
