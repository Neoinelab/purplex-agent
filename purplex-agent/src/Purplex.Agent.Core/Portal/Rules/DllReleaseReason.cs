using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>DLL이 보낸 해제 사유 글자를 미적용 이유로 나눈다(PORTAL-004 BR-51).</summary>
public static class DllReleaseReason
{
    // 네이티브의 글자 그대로다. 옛 LDAP DLL(25초)이 업그레이드 중에 아직 떠 있을 수 있어 함께 읽는다.
    private const string LdapWaitExpired = "첫 후킹 설정 문서 대기 시간 초과 (10초)";
    private const string LegacyLdapWaitExpired = "첫 후킹 설정 문서 대기 시간 초과 (25초)";
    private const string RpcWaitExpired = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";

    /// <summary>다듬기 전의 글자를 대소문자까지 그대로 견준다.</summary>
    public static string Classify(string reason) =>
        reason is LdapWaitExpired or LegacyLdapWaitExpired or RpcWaitExpired
            ? NotAppliedReasons.TimeOver
            : NotAppliedReasons.Fail;
}
