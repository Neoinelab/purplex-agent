using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A9: 인터페이스는 계약만 둔다. 추상이 아닌 메서드·접근자·정적 생성자와 const 아닌 필드를 잡는다(BR-31).</summary>
internal static class InterfaceDefaultRule
{
    private static readonly string[] AccessorPrefixes = ["get_", "set_", "add_", "remove_", "raise_"];

    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes.Where(t => t.IsInterface))
        {
            var name = TypeNames.Of(type);
            var bodies = type.GetMethods(TypeShapes.EveryDeclaredMember).Where(m => !m.IsAbstract).Select(MemberName);
            var initializer = type.TypeInitializer is null ? [] : new[] { ".cctor" };
            var fields = type.GetFields(TypeShapes.EveryDeclaredMember).Where(f => !f.IsLiteral).Select(f => f.Name);
            keys.UnionWith(bodies.Concat(initializer).Concat(fields).Select(member => $"{name}::{member}"));
        }

        return keys.Select(k => new Violation(k)).ToList();
    }

    private static string MemberName(MethodInfo method)
    {
        if (!method.IsSpecialName)
        {
            return method.Name;
        }

        var prefix = AccessorPrefixes.FirstOrDefault(p => method.Name.StartsWith(p, StringComparison.Ordinal));
        return prefix is null ? method.Name : method.Name[prefix.Length..];
    }
}
