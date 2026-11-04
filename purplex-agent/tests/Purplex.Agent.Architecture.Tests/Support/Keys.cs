using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Support;

/// <summary>기대 키를 표본 타입에서 만들어 이름공간 문자열을 테스트마다 되풀이하지 않는다.</summary>
internal static class Keys
{
    public static string Of<T>(string suffix) => typeof(T).FullName + suffix;

    public static string Of(Type type, string suffix) => type.FullName + suffix;

    /// <summary>결과를 서수 정렬한 키 목록으로 바꿔 "정확히 같은 집합"을 단언할 수 있게 한다.</summary>
    public static IReadOnlyList<string> From(IEnumerable<Violation> violations) =>
        violations.Select(v => v.Key).Order(StringComparer.Ordinal).ToList();

    public static IReadOnlyList<string> Sorted(params string[] keys) =>
        keys.Order(StringComparer.Ordinal).ToList();
}
