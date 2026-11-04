using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Support;

/// <summary>검사기 테스트의 검사 범위를 표본으로 한정한다(BR-44). 표본은 실제 검사 범위에 들어가지 않는다.</summary>
internal static class SampleScopes
{
    private static readonly Type[] SampleTypes = typeof(SampleScopes).Assembly.GetTypes();

    /// <summary>이름공간과 그 하위 이름공간의 타입(컴파일러 생성 중첩 타입 포함).</summary>
    public static InspectionScope Namespace(string ns) => InspectionScope.Of(TypesIn(ns));

    /// <summary>이름공간 여러 개를 합친 범위.</summary>
    public static InspectionScope Namespaces(params string[] namespaces) =>
        InspectionScope.Of(namespaces.SelectMany(TypesIn));

    /// <summary>타입 하나와 그 안에 중첩된 타입(람다·상태 기계 포함).</summary>
    public static InspectionScope TypeTree(Type root) =>
        InspectionScope.Of(SampleTypes.Where(t => IsWithin(t, root)));

    private static IEnumerable<Type> TypesIn(string ns) =>
        SampleTypes.Where(t => t.Namespace == ns || (t.Namespace?.StartsWith(ns + ".", StringComparison.Ordinal) ?? false));

    private static bool IsWithin(Type type, Type root)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
        {
            if (current == root)
            {
                return true;
            }
        }

        return false;
    }
}
