using System.Text;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>빈 규칙 파일 내용. contracts/rules의 빈 문서와 바이트가 같아야 한다(BR-31).</summary>
public static class EmptyRuleDocuments
{
    public const string LdapFileName = "ldap-rules.json";
    public const string RpcFileName = "rpc-rules.json";

    public static byte[] For(string fileName) => fileName switch
    {
        LdapFileName => Document("LdapRuleSet"),
        RpcFileName => Document("RpcRuleSet"),
        _ => throw new ArgumentOutOfRangeException(nameof(fileName), fileName, "빈 규칙 문서가 없는 파일 이름입니다."),
    };

    private static byte[] Document(string kind) =>
        new UTF8Encoding(false).GetBytes($"{{\n  \"apiVersion\": \"purplex/v1\",\n  \"kind\": \"{kind}\",\n  \"rules\": []\n}}\n");
}
