using System.Text.RegularExpressions;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// 타입 단순 이름을 단어로 나눠 LDAP/RPC 표지 단어를 뺀 중립 이름을 만든다(BR-40).
/// <c>Grpc</c>는 한 단어라 표지가 아니다.
/// </summary>
internal sealed partial record TypeNameWords(string Neutral, bool HasMarker)
{
    public static TypeNameWords Of(string simpleName)
    {
        var tick = simpleName.IndexOf('`', StringComparison.Ordinal);
        var bare = tick >= 0 ? simpleName[..tick] : simpleName;
        var words = WordPattern().Matches(bare).Select(m => m.Value).ToList();
        var kept = words.Where(w => !IsMarker(w)).ToList();
        return new TypeNameWords(string.Concat(kept), kept.Count != words.Count);
    }

    private static bool IsMarker(string word) =>
        word.Equals("ldap", StringComparison.OrdinalIgnoreCase) || word.Equals("rpc", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+")]
    private static partial Regex WordPattern();
}
