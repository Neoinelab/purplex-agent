using System.Text;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>설치 때 만드는 규칙 파일 내용. contracts/rules의 예시와 바이트가 같아야 한다(INS-002 BR-31, LDAP-008 BR-27).</summary>
public static class EmptyRuleDocuments
{
    public const string LdapFileName = "ldap-rules.json";
    public const string RpcFileName = "rpc-rules.json";

    // 상한 기본값의 기준은 네이티브다. 여기서는 관리자가 고칠 수 있게 보여 주려고 적는다(LDAP-008 BR-27).
    private const string LdapSettings =
        "  \"settings\": {\n"
        + "    \"debug\": false,\n"
        + "    \"inputLimits\": {\n"
        + "      \"maxFieldBytes\": 1048576,\n"
        + "      \"maxFilterDepth\": 32,\n"
        + "      \"maxFilterItems\": 65536,\n"
        + "      \"maxFilterBytes\": 1048576,\n"
        + "      \"maxAttributeCount\": 65536,\n"
        + "      \"maxAttributeBytes\": 4194304\n"
        + "    }\n"
        + "  },\n";

    public static byte[] For(string fileName) => fileName switch
    {
        LdapFileName => Document("LdapRuleSet", LdapSettings),
        RpcFileName => Document("RpcRuleSet", string.Empty),
        _ => throw new ArgumentOutOfRangeException(nameof(fileName), fileName, "빈 규칙 문서가 없는 파일 이름입니다."),
    };

    private static byte[] Document(string kind, string settings) =>
        new UTF8Encoding(false).GetBytes($"{{\n  \"apiVersion\": \"purplex/v1\",\n  \"kind\": \"{kind}\",\n{settings}  \"rules\": []\n}}\n");
}
