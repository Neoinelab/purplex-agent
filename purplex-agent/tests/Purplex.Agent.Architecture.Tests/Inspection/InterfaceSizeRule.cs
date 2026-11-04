namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A7: 인터페이스에 선언한 메서드(접근자 제외)·속성·이벤트가 7개를 넘지 않는다(BR-28). 상속한 멤버는 세지 않는다.</summary>
internal static class InterfaceSizeRule
{
    private const int Limit = 7;

    public static IReadOnlyList<Violation> Check(InspectionScope scope) =>
        scope.OwnedTypes
            .Where(t => t.IsInterface)
            .Select(t => (Type: t, Count: DeclaredMemberCount(t)))
            .Where(x => x.Count > Limit)
            .Select(x => new Violation(TypeNames.Of(x.Type), $"멤버 {x.Count}개"))
            .OrderBy(v => v.Key, StringComparer.Ordinal)
            .ToList();

    private static int DeclaredMemberCount(Type type) =>
        type.GetMethods(TypeShapes.EveryDeclaredMember).Count(m => !m.IsSpecialName)
        + type.GetProperties(TypeShapes.EveryDeclaredMember).Length
        + type.GetEvents(TypeShapes.EveryDeclaredMember).Length;
}
