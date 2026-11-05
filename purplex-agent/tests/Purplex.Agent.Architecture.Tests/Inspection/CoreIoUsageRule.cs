using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A2 중 IL 멤버 참조(BR-16)와 P/Invoke 표시(BR-17). 람다·async 본문이 생성 타입에 들어가므로 BR-8 제외를 쓰지 않고,
/// 키는 감싼 사용자 타입으로 바꿔 순번이 남지 않게 한다.
/// </summary>
internal static class CoreIoUsageRule
{
    public static IReadOnlyList<Violation> Check(InspectionScope coreScope)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var method in coreScope.Types.SelectMany(BodiesOf))
        {
            if (method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            {
                keys.Add($"{GeneratedCode.UserMemberKey(method)} -> P/Invoke");
                continue;
            }

            var caller = TypeNames.Of(GeneratedCode.EnclosingUserType(method.DeclaringType!));
            foreach (var target in ForbiddenTargets(method))
            {
                keys.Add($"{caller} -> {target}");
            }
        }

        return keys.Select(k => new Violation(k)).ToList();
    }

    private static IEnumerable<MethodBase> BodiesOf(Type type) =>
        type.GetMethods(TypeShapes.EveryDeclaredMember).Cast<MethodBase>().Concat(type.GetConstructors(TypeShapes.EveryDeclaredMember));

    private static IEnumerable<string> ForbiddenTargets(MethodBase method) =>
        IlReader.Read(method)
            .Select(instruction => IlReader.ResolveToken(method, instruction))
            .OfType<MemberInfo>()
            .Select(IoApiCatalog.Describe)
            .OfType<string>();
}
