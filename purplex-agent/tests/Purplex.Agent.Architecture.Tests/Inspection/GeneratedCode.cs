using System.CodeDom.Compiler;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>BR-8 공통 제외 판정과, 생성 코드를 사람이 쓴 타입·메서드 이름으로 되돌리는 일(BR-16·BR-23).</summary>
internal static class GeneratedCode
{
    public static bool CarriesCompilerMark(MemberInfo member) =>
        member.Name.Contains('<', StringComparison.Ordinal) || member.IsDefined(typeof(CompilerGeneratedAttribute), false);

    public static bool CarriesGeneratorAttribute(MemberInfo member) => member.IsDefined(typeof(GeneratedCodeAttribute), false);

    /// <summary>자기 자신과 감싼 타입 어느 것도 생성 코드가 아닌 타입.</summary>
    public static bool IsUserType(Type type)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
        {
            if (CarriesCompilerMark(current) || CarriesGeneratorAttribute(current))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsUserMember(MemberInfo member) => !CarriesCompilerMark(member) && !CarriesGeneratorAttribute(member);

    /// <summary>람다·상태 기계 타입을 감싼 가장 가까운 사용자 타입. 그런 타입이 없으면 자기 자신.</summary>
    public static Type EnclosingUserType(Type type)
    {
        var current = type;
        while (CarriesCompilerMark(current) && current.DeclaringType is not null)
        {
            current = current.DeclaringType;
        }

        return current;
    }

    /// <summary><c>&lt;Ping&gt;g____PInvoke|0_0</c> 같은 이름에서 사용자가 쓴 메서드 이름 <c>Ping</c>을 꺼낸다.</summary>
    public static string UserMethodName(MethodBase method)
    {
        var name = method.Name;
        if (!name.StartsWith('<'))
        {
            return name;
        }

        var close = name.IndexOf('>', StringComparison.Ordinal);
        return close > 1 ? name[1..close] : name;
    }

    /// <summary>메서드가 실제로 속한 사용자 타입 이름과 사용자 메서드 이름.</summary>
    public static string UserMemberKey(MethodBase method) =>
        $"{TypeNames.Of(EnclosingUserType(method.DeclaringType!))}::{UserMethodName(method)}";
}
