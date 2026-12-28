namespace Purplex.Agent.Core.Startup;

/// <summary>
/// LDAP DLL의 해제 사유 가운데 다시 주입해도 되는 것. 글자는 네이티브와 맞춘 계약이다(<c>contracts/ldap-event/release-reasons.fields.tsv</c>).
/// 모르는 사유는 다시 주입하지 않는다. LSASS에서는 보호가 없는 것보다 서버가 죽는 것이 더 위험하기 때문이다.
/// </summary>
public static class LdapReleaseReasons
{
    public static bool AllowsReinjection(string reason) => reason is
        "첫 후킹 설정 문서 대기 시간 초과 (10초)" or
        "후킹을 시작하지 못했습니다" or
        "DLL 작업 오류" or
        "제거 신호 또는 DLL 작업 종료";
}
