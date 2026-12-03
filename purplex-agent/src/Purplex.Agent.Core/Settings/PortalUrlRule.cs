namespace Purplex.Agent.Core.Settings;

/// <summary>ServerPortalUrl 판정(PORTAL-001 BR-1). 설정 읽기와 설치 속성 검증이 같은 기준을 쓴다.</summary>
public static class PortalUrlRule
{
    public const string AllowedText = "http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL";

    public static bool IsPlainHttpUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var isHttp = uri.Scheme is "http" or "https";
        return isHttp && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
    }
}
