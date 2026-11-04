using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A11: 협력자 속성이 4개 이상인 비 record 클래스(묶음)를 생성자로 받지 않는다(BR-35~BR-37).
/// 묶음이 있는 것만으로는 위반이 아니며, 그것을 주입받는 생성자가 위반이다.
/// </summary>
internal static class CollaboratorBundleRule
{
    private const int BundleThreshold = 4;

    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var found = new SortedDictionary<string, Violation>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes)
        {
            var parameters = type.GetConstructors(TypeShapes.DeclaredInstance).SelectMany(c => c.GetParameters());
            foreach (var parameter in parameters)
            {
                var count = CollaboratorCount(scope, parameter.ParameterType);
                if (count >= BundleThreshold)
                {
                    var key = $"{TypeNames.Of(type)} <- {TypeNames.Of(parameter.ParameterType)}";
                    found.TryAdd(key, new Violation(key, $"협력자 속성 {count}개"));
                }
            }
        }

        return found.Values.ToList();
    }

    /// <summary>묶음 후보가 아니면 0.</summary>
    private static int CollaboratorCount(InspectionScope scope, Type candidate)
    {
        if (!candidate.IsClass || !scope.Owns(candidate) || TypeShapes.IsCompilerRecord(candidate))
        {
            return 0;
        }

        return candidate.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Count(p => CountsAsCollaborator(scope, p.PropertyType));
    }

    private static bool CountsAsCollaborator(InspectionScope scope, Type type)
    {
        if (type == typeof(TimeProvider))
        {
            return true;
        }

        if (type.IsInterface)
        {
            return scope.Owns(type) || (type.Namespace?.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal) ?? false);
        }

        var isStaticClass = type.IsAbstract && type.IsSealed;
        return type.IsClass && scope.Owns(type) && !TypeShapes.IsCompilerRecord(type) && !isStaticClass && !TypeShapes.IsDelegate(type);
    }
}
