using System.Globalization;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>RPC-005 시험이 파일로 두는 규칙 문서 글자(운영자가 쓰는 원본 형식).</summary>
public static class PlatformFilterFiles
{
    public const string Reg = "338cd001-2244-31f1-aaaa-900038001003";
    public const string Efs = "df1941c5-fe89-4e79-bf10-463657acf44d";
    public const string Drs = "e3514235-4b06-11d1-ab04-00c04fc2dcd2";

    public const string EmptyRules = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"rules\":[]}";

    public const string EfsRule = "{\"name\":\"EFSRPC 원격 호출 차단\",\"action\":\"block\",\"target\":\"platform\",\"match\":{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}}";

    /// <summary>EFSRPC 규칙 하나만 남긴 파일. 계획은 "block 1 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단"과 기록 필터 하나다.</summary>
    public static string EfsOnly => Document(EfsRule);

    public const string EfsOnlyLine = "block 1 uuid=" + Efs + " protocol=remote | EFSRPC 원격 호출 차단";

    /// <summary>S-05와 같은 규칙 세 개(관리 허용, DCSync 차단=opnum, EFS 차단). audit은 기본값(참)이다.</summary>
    public static string OpnumMixed => Document(
        "{\"name\":\"관리 허용\",\"action\":\"allow\",\"target\":\"platform\",\"match\":{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.5\"}}",
        "{\"name\":\"DCSync 차단\",\"action\":\"block\",\"target\":\"platform\",\"match\":{\"uuid\":\"" + Drs + "\",\"opnum\":3}}",
        "{\"name\":\"EFS 차단\",\"action\":\"block\",\"target\":\"platform\",\"match\":{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}}");

    /// <summary>이름 r1~r6의 opnum 조건 block 규칙 여섯 개와 EFSRPC 차단 규칙 하나.</summary>
    public static string SixOpnumRulesAndEfs() => Document(
        [.. Enumerable.Range(1, 6).Select(number => "{\"name\":\"r" + number.ToString(CultureInfo.InvariantCulture)
            + "\",\"action\":\"block\",\"target\":\"platform\",\"match\":{\"uuid\":\"" + Drs + "\",\"opnum\":" + number.ToString(CultureInfo.InvariantCulture) + "}}"), EfsRule]);

    /// <summary>모든 규칙이 audit false인 파일(기록 필터가 없다).</summary>
    public static string NoAudit => Document(
        "{\"name\":\"EFS 차단\",\"action\":\"block\",\"target\":\"platform\",\"audit\":false,\"match\":{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}}");

    /// <summary>b3.json의 첫 규칙 protocol을 "tcp"로 바꾼 파일. 검증 오류는 rules[0].match.protocol이다.</summary>
    public static string B3WithTcpProtocol() =>
        System.Text.Encoding.UTF8.GetString(PlatformFilterRig.B3Bytes()).Replace("\"protocol\": \"remote\"", "\"protocol\": \"tcp\"", StringComparison.Ordinal);

    public const string TcpError =
        "rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (tcp)";

    private static string Document(params string[] rules) =>
        "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"rules\":[" + string.Join(",", rules) + "]}";
}
