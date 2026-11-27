namespace Purplex.Agent.Core.Portal;

/// <summary>포털 토큰. 글자로 바꾸면 값 대신 숨김 표시가 나와 로그 인자로 넘어가도 새지 않는다(PORTAL-001 BR-10).</summary>
public sealed class PortalToken
{
    private readonly string _value;

    internal PortalToken(string value)
    {
        _value = value;
    }

    /// <summary>헤더에 실을 때만 부른다.</summary>
    public string Reveal() => _value;

    public override string ToString() => "(숨김)";
}
