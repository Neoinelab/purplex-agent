using System.Text.Json;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>LDAP-007 시나리오의 예 값과 users 조건이 든 LDAP 규칙 문서. 문서는 purplex-rules.dll 검증을 통과한다.</summary>
public static class UserSidSamples
{
    public const string Alice = @"CORP\alice";
    public const string AliceSid = "S-1-5-21-1-2-3-1105";
    public const string Ghost = @"CORP\ghost";

    /// <summary>match.users에 <paramref name="users"/>를 둔 규칙 하나짜리 문서.</summary>
    public static string UserRules(params string[] users) => JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["apiVersion"] = "purplex/v1",
        ["kind"] = "LdapRuleSet",
        ["rules"] = new[]
        {
            new Dictionary<string, object>
            {
                ["name"] = "users",
                ["action"] = "block",
                ["match"] = new Dictionary<string, object> { ["users"] = users },
            },
        },
    });

    /// <summary>후킹 설정 문서 첫 규칙의 match.users 값.</summary>
    public static string[] UsersOf(ReadOnlyMemory<byte> hookDocument)
    {
        using var document = JsonDocument.Parse(hookDocument);
        var rule = document.RootElement.GetProperty("ruleSet").GetProperty("rules")[0];
        return rule.GetProperty("match").GetProperty("users").EnumerateArray().Select(user => user.GetString()!).ToArray();
    }
}
