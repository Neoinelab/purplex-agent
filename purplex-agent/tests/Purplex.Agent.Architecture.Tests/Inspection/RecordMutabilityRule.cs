namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A6: record는 만든 뒤 바뀌지 않는다. init 아닌 setter와 readonly 아닌 사용자 필드를 잡는다(BR-26).</summary>
internal static class RecordMutabilityRule
{
    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes.Where(TypeShapes.IsCompilerRecord))
        {
            var name = TypeNames.Of(type);
            var setters = type.GetProperties(TypeShapes.DeclaredInstance)
                .Where(p => TypeShapes.WritableSetter(p) is not null)
                .Select(p => p.Name);
            var fields = type.GetFields(TypeShapes.DeclaredInstance)
                .Where(f => !f.IsInitOnly && GeneratedCode.IsUserMember(f))
                .Select(f => f.Name);
            keys.UnionWith(setters.Concat(fields).Select(member => $"{name}::{member}"));
        }

        return keys.Select(k => new Violation(k)).ToList();
    }
}
