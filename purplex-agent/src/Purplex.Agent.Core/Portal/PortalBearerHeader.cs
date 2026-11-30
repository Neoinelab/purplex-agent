namespace Purplex.Agent.Core.Portal;

/// <summary>WebSocket과 REST가 같은 인증 헤더 값을 쓰도록 한 곳에서 만든다(BR-9).</summary>
public static class PortalBearerHeader
{
    public static string Value(PortalToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return "Bearer " + token.Reveal();
    }
}
