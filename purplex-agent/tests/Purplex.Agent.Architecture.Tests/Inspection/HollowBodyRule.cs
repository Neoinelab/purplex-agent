namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A10: 구체 클래스가 사용자 인터페이스 멤버를 할 일 없는 본문으로 직접 구현하지 않는다(BR-33).
/// 프레임워크 인터페이스(IDisposable 등)와 추상 클래스는 대상이 아니다(BR-34).
/// </summary>
internal static class HollowBodyRule
{
    public static IReadOnlyList<Violation> Check(InspectionScope scope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in scope.OwnedTypes.Where(t => t.IsClass && !t.IsAbstract))
        {
            foreach (var contract in type.GetInterfaces().Where(scope.Owns))
            {
                var map = type.GetInterfaceMap(contract);
                for (var i = 0; i < map.TargetMethods.Length; i++)
                {
                    var target = map.TargetMethods[i];
                    if (target.DeclaringType == type && HollowBodyPatterns.IsHollow(target))
                    {
                        keys.Add($"{TypeNames.Of(type)}::{TypeNames.Of(contract)}.{map.InterfaceMethods[i].Name}");
                    }
                }
            }
        }

        return keys.Select(k => new Violation(k)).ToList();
    }
}
