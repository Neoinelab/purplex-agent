using System.Text;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 필터 계획 테스트가 쓰는 정규화 문서 만들기. 정규화 문서는 apiVersion·kind·metadata·rules로 이뤄지고 규칙마다 name·action·audit이 있다.
/// 조건이 없는 규칙은 match 키 자체가 없다(RULE-001 BR-48, RPC-005 BR-2). Windows 필터 계획은 target이 platform·both인 규칙만 쓰므로(RPC-006 BR-15)
/// 도우미의 기본 target은 platform이다.
/// </summary>
internal static class PlatformDocuments
{
    public const string Reg = "338cd001-2244-31f1-aaaa-900038001003";
    public const string Efs = "df1941c5-fe89-4e79-bf10-463657acf44d";
    public const string Drs = "e3514235-4b06-11d1-ab04-00c04fc2dcd2";

    public static byte[] Document(params string[] rules) => new UTF8Encoding(false).GetBytes(
        "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"metadata\":{\"version\":null,\"updatedAt\":\"2026-11-04T00:00:00Z\"},\"rules\":["
        + string.Join(",", rules) + "]}");

    /// <summary><paramref name="matchJson"/>이 null이면 match 키를, <paramref name="targetJson"/>이 null이면 target 키를 쓰지 않는다(dll 규칙).</summary>
    public static string Rule(string name, string action, string? matchJson, bool audit = true, string? targetJson = "\"platform\"") =>
        "{\"name\":\"" + name + "\",\"action\":\"" + action + "\",\"audit\":" + (audit ? "true" : "false")
        + ",\"verbose\":false" + (targetJson is null ? string.Empty : ",\"target\":" + targetJson)
        + (matchJson is null ? string.Empty : ",\"match\":" + matchJson) + "}";

    /// <summary>S-05·S-06의 규칙 세 개: (0) 관리 허용, (1) DCSync 차단(opnum), (2) EFS 차단. 모두 audit true.</summary>
    public static byte[] OpnumMixedDocument() => Document(
        Rule("관리 허용", "allow", "{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.5\"}"),
        Rule("DCSync 차단", "block", "{\"uuid\":\"" + Drs + "\",\"opnum\":3}"),
        Rule("EFS 차단", "block", "{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}"));
}
