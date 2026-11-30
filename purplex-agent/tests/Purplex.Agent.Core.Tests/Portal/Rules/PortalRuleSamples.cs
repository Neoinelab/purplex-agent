using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// PORTAL-002 시험이 쓰는 규칙 문서(시나리오의 문서 L0·L1·L2·R0·R1)와 포털 배포 메시지를 만드는 도구. 문서는 모두 purplex-rules.dll 검증을 통과한다.
/// Service.Tests도 링크해서 쓴다.
/// </summary>
public static class PortalRuleSamples
{
    /// <summary>디스크에 이미 있던 LDAP 문서(시나리오의 문서 L0).</summary>
    public const string L0 = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"4"},"rules":[{"name":"기존 규칙","action":"block","match":{"operations":["search"],"attributes":["userPassword"]}}]}""";

    /// <summary>시나리오의 문서 L1.</summary>
    public const string L1 = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"5"},"rules":[{"name":"LAPS 읽기 차단","action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}}]}""";

    /// <summary>운영자가 고친 LDAP 문서(시나리오의 문서 L2).</summary>
    public const string L2 = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"6"},"rules":[{"name":"비밀번호 차단","action":"block","match":{"operations":["search"],"attributes":["unicodePwd"]}}]}""";

    /// <summary>디스크에 이미 있던 RPC 문서.</summary>
    public const string R0 = """{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":"6"},"rules":[{"name":"기존 RPC 규칙","action":"block","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","opnum":2}}]}""";

    /// <summary>들여쓰기와 "*"와 "on"이 있고 updatedAt에 시간대 오프셋이 있는 LDAP 문서. 조회가 글자를 바꾸지 않는지 보는 시험용이다.</summary>
    public static string LdapIndented { get; } = string.Join(
        "\n",
        "{",
        "  \"apiVersion\": \"purplex/v1\",",
        "  \"kind\": \"LdapRuleSet\",",
        "  \"metadata\": {",
        "    \"version\": \"9\",",
        "    \"updatedAt\": \"2026-11-02T18:00:00+09:00\"",
        "  },",
        "  \"rules\": [",
        "    {",
        "      \"name\": \"속성 차단\",",
        "      \"action\": \"block\",",
        "      \"audit\": \"on\",",
        "      \"match\": { \"scope\": \"*\", \"operations\": [\"search\"], \"attributes\": [\"unicodePwd\"] }",
        "    }",
        "  ]",
        "}");

    /// <summary>모르는 키 하나가 있어 검증을 통과하지 못하는 LDAP 문서.</summary>
    public const string LdapUnknownKey = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","unknown":1,"rules":[]}""";

    /// <summary>검증에 실패하는 RPC 문서(opnum 범위 밖).</summary>
    public const string RpcBadOpnum = """{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[{"name":"x","action":"block","match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":70000}}]}""";

    public static string Distinct(string name) =>
        $$$"""{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"{{{name}}}"},"rules":[{"name":"규칙 {{{name}}}","action":"block","match":{"operations":["search"],"attributes":["attr{{{name}}}"]}}]}""";

    /// <summary>PRD 부록 B.5의 RPC 문서(시나리오의 문서 R1). 예시 파일 rpc-config-push.portal.json 안의 글자다.</summary>
    public static string R1 { get; } = DocumentOf(PortalSamples.Fixture("rpc-config-push.portal.json"));

    public static string PushOf(string messageType, string document) =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["messageType"] = messageType, ["data"] = new Dictionary<string, string> { ["document"] = document } });

    public static string LdapPush(string document) => PushOf("ldap_config_push", document);

    public static string RpcPush(string document) => PushOf("rpc_config_push", document);

    public static string Pull(string kind) => $$"""{"messageType":"{{kind}}_config_pull"}""";

    public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    public static string DocumentOf(string pushMessage)
    {
        using var message = JsonDocument.Parse(pushMessage);
        return message.RootElement.GetProperty("data").GetProperty("document").GetString()!;
    }

    public static string Fixture(string name) => ContractSamples.ReadText("portal-ws/" + name);
}
