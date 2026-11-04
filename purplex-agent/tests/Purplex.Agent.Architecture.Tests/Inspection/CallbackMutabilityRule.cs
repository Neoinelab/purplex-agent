namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A8: 밖에서 바꿀 수 있는 인스턴스 대리자 속성·필드를 두지 않는다(BR-29). event·init·private set·readonly는 허용(BR-30).
/// 정적 대리자는 A4가 본다.
/// </summary>
internal static class CallbackMutabilityRule
{
    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes)
        {
            var name = TypeNames.Of(type);
            var properties = type.GetProperties(TypeShapes.DeclaredInstance)
                .Where(p => GeneratedCode.IsUserMember(p) && TypeShapes.IsDelegate(p.PropertyType))
                .Where(p => TypeShapes.WritableSetter(p) is { IsPrivate: false })
                .Select(p => p.Name);
            var fields = type.GetFields(TypeShapes.DeclaredInstance)
                .Where(f => GeneratedCode.IsUserMember(f) && TypeShapes.IsDelegate(f.FieldType))
                .Where(f => !f.IsInitOnly && !f.IsPrivate)
                .Select(f => f.Name);
            keys.UnionWith(properties.Concat(fields).Select(member => $"{name}::{member}"));
        }

        return keys.Select(k => new Violation(k)).ToList();
    }
}
