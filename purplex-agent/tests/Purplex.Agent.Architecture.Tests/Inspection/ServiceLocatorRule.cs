using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>컴포지션 루트: 이 어셈블리의 이 이름공간과 그 아래만 IServiceProvider를 다룰 수 있다(BR-20).</summary>
internal sealed record CompositionRoot(Assembly Assembly, string Namespace)
{
    public bool Contains(Type type) =>
        type.Assembly == Assembly
        && (type.Namespace == Namespace || (type.Namespace?.StartsWith(Namespace + ".", StringComparison.Ordinal) ?? false));
}

/// <summary>A3: 컴포지션 루트 밖에서 IServiceProvider를 필드·속성·매개변수로 갖지 않는다(BR-19).</summary>
internal static class ServiceLocatorRule
{
    public static IReadOnlyList<Violation> Check(InspectionScope scope, CompositionRoot? root)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes.Where(t => root?.Contains(t) != true))
        {
            keys.UnionWith(PlacesOf(type).Select(place => $"{TypeNames.Of(type)}::{place}"));
        }

        return keys.Select(k => new Violation(k)).ToList();
    }

    private static IEnumerable<string> PlacesOf(Type type)
    {
        var fields = type.GetFields(TypeShapes.EveryDeclaredMember)
            .Where(f => GeneratedCode.IsUserMember(f) && IsLocator(f.FieldType))
            .Select(f => f.Name);
        var properties = type.GetProperties(TypeShapes.EveryDeclaredMember)
            .Where(p => GeneratedCode.IsUserMember(p) && IsLocator(p.PropertyType))
            .Select(p => p.Name);
        var constructors = type.GetConstructors(TypeShapes.DeclaredInstance)
            .SelectMany(c => LocatorParameters(c, ".ctor"));
        var methods = type.GetMethods(TypeShapes.EveryDeclaredMember)
            .Where(m => !m.IsSpecialName && GeneratedCode.IsUserMember(m))
            .SelectMany(m => LocatorParameters(m, m.Name));
        return fields.Concat(properties).Concat(constructors).Concat(methods);
    }

    private static IEnumerable<string> LocatorParameters(MethodBase method, string name) =>
        method.GetParameters().Where(p => IsLocator(p.ParameterType)).Select(p => $"{name}/{p.Name}");

    private static bool IsLocator(Type type)
    {
        var plain = type.IsByRef ? type.GetElementType()! : type;
        return typeof(IServiceProvider).IsAssignableFrom(plain);
    }
}
