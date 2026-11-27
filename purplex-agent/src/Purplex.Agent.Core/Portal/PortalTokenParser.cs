namespace Purplex.Agent.Core.Portal;

/// <summary>풀어낸 글자에서 토큰을 고른다(BR-8). 헤더 한 줄에 그대로 넣을 수 없는 글자면 null이다.</summary>
public static class PortalTokenParser
{
    public static PortalToken? Parse(string decrypted)
    {
        ArgumentNullException.ThrowIfNull(decrypted);
        var trimmed = decrypted.Trim();
        var valid = trimmed.Length > 0 && !trimmed.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
        return valid ? new PortalToken(trimmed) : null;
    }
}
