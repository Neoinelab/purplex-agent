using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A5: P/Invoke 선언은 자기 타입이나 바깥 타입의 이름이 NativeMethods로 끝날 때만 둔다(BR-23).
/// LibraryImport가 만든 내부 선언도 봐야 하므로 생성 코드를 빼지 않는다.
/// </summary>
internal static class NativeDeclarationRule
{
    private const string Suffix = "NativeMethods";

    public static IReadOnlyList<Violation> Check(InspectionScope scope) =>
        scope.Types
            .SelectMany(t => t.GetMethods(TypeShapes.EveryDeclaredMember))
            .Where(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl) && !IsInNativeMethodsType(m.DeclaringType!))
            .Select(GeneratedCode.UserMemberKey)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(k => new Violation(k))
            .ToList();

    private static bool IsInNativeMethodsType(Type type)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
        {
            if (current.Name.EndsWith(Suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
