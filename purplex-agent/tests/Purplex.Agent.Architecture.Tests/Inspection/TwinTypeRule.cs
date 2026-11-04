using System.Globalization;
using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A12: 중립 이름이 같고 선언 멤버 이름이 많이 겹치는 LDAP/RPC 짝을 잡는다(BR-39~BR-42).
/// record·enum·대리자는 파이프별 형식이라 빼고, 중첩 타입은 바깥 타입과 함께 보므로 뺀다.
/// </summary>
internal static class TwinTypeRule
{
    // 유사도 0.6 이상 = 교집합 × 5 ≥ 합집합 × 3. 정수로 비교해 부동소수 경계 오차를 없앤다.
    private const int ThresholdNumerator = 3;
    private const int ThresholdDenominator = 5;

    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var candidates = scope.OwnedTypes.Where(IsCandidate).Select(t => (Type: t, Words: TypeNameWords.Of(t.Name))).ToList();
        var found = new SortedDictionary<string, Violation>(StringComparer.Ordinal);
        foreach (var group in candidates.GroupBy(c => c.Words.Neutral, StringComparer.Ordinal))
        {
            var members = group.ToList();
            for (var i = 0; i < members.Count; i++)
            {
                for (var j = i + 1; j < members.Count; j++)
                {
                    var (a, b) = (members[i], members[j]);
                    if (a.Type.Name != b.Type.Name && (a.Words.HasMarker || b.Words.HasMarker)
                        && Compare(a.Type, b.Type) is { } violation)
                    {
                        found.TryAdd(violation.Key, violation);
                    }
                }
            }
        }

        return found.Values.ToList();
    }

    private static bool IsCandidate(Type type) =>
        !type.IsNested
        && !type.IsEnum
        && !TypeShapes.IsDelegate(type)
        && !TypeShapes.IsCompilerRecord(type)
        && (type.IsClass || type.IsInterface || type.IsValueType);

    private static Violation? Compare(Type first, Type second)
    {
        var left = SurfaceNames(first);
        var right = SurfaceNames(second);
        if (left.Count == 0 || right.Count == 0)
        {
            return null;
        }

        var shared = left.Intersect(right, StringComparer.Ordinal).Count();
        var union = left.Union(right, StringComparer.Ordinal).Count();
        if (shared * ThresholdDenominator < union * ThresholdNumerator)
        {
            return null;
        }

        var names = new[] { TypeNames.Of(first), TypeNames.Of(second) }.Order(StringComparer.Ordinal).ToArray();
        var similarity = ((double)shared / union).ToString("0.00", CultureInfo.InvariantCulture);
        return new Violation($"{names[0]} ~ {names[1]}", $"유사도 {similarity}");
    }

    private static HashSet<string> SurfaceNames(Type type)
    {
        var fields = type.GetFields(TypeShapes.EveryDeclaredMember).Where(GeneratedCode.IsUserMember).Select(f => f.Name);
        var properties = type.GetProperties(TypeShapes.EveryDeclaredMember).Where(GeneratedCode.IsUserMember).Select(p => p.Name);
        var methods = type.GetMethods(TypeShapes.EveryDeclaredMember)
            .Where(m => !m.IsSpecialName && GeneratedCode.IsUserMember(m) && !OverridesObject(m))
            .Select(m => m.Name);
        return new HashSet<string>(fields.Concat(properties).Concat(methods), StringComparer.Ordinal);
    }

    private static bool OverridesObject(MethodInfo method) =>
        method.GetBaseDefinition().DeclaringType == typeof(object) && method.DeclaringType != typeof(object);
}
