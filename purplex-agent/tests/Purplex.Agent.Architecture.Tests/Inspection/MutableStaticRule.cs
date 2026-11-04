using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A4: 쓰기 가능한 정적 필드·정적 속성·가변 컬렉션 static readonly를 두지 않는다(BR-21·BR-22).</summary>
internal static class MutableStaticRule
{
    private static readonly HashSet<Type> MutableGenericCollections =
    [
        typeof(List<>), typeof(Dictionary<,>), typeof(HashSet<>), typeof(SortedSet<>), typeof(SortedDictionary<,>),
        typeof(SortedList<,>), typeof(Queue<>), typeof(Stack<>), typeof(LinkedList<>),
    ];

    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes)
        {
            var name = TypeNames.Of(type);
            keys.UnionWith(WritableStatics(type).Select(member => $"{name}::{member}"));
        }

        return keys.Select(k => new Violation(k)).ToList();
    }

    private static IEnumerable<string> WritableStatics(Type type)
    {
        // 필드형 정적 이벤트의 숨은 필드는 컴파일러 생성으로 빠지므로 이벤트 이름으로 따로 센다.
        var events = type.GetEvents(TypeShapes.DeclaredStatic)
            .Where(e => type.GetField(e.Name, TypeShapes.DeclaredStatic) is { IsInitOnly: false })
            .Select(e => e.Name);
        var fields = type.GetFields(TypeShapes.DeclaredStatic)
            .Where(f => GeneratedCode.IsUserMember(f) && IsWritable(f))
            .Select(f => f.Name);
        var properties = type.GetProperties(TypeShapes.DeclaredStatic)
            .Where(p => GeneratedCode.IsUserMember(p) && TypeShapes.WritableSetter(p) is not null)
            .Select(p => p.Name);
        return events.Concat(fields).Concat(properties);
    }

    private static bool IsWritable(FieldInfo field) =>
        !field.IsLiteral && (!field.IsInitOnly || IsMutableCollection(field.FieldType));

    private static bool IsMutableCollection(Type type)
    {
        if (type.IsArray)
        {
            return true;
        }

        if (type.IsGenericType && MutableGenericCollections.Contains(type.GetGenericTypeDefinition()))
        {
            return true;
        }

        return type.Namespace == "System.Collections.Concurrent"
            || type == typeof(System.Collections.ArrayList)
            || type == typeof(System.Collections.Hashtable);
    }
}
