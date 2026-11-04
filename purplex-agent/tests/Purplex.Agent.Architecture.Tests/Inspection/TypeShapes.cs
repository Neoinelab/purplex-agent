using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>여러 규칙이 함께 쓰는 형식·멤버 모양 판별.</summary>
internal static class TypeShapes
{
    private const BindingFlags AnyAccess = BindingFlags.Public | BindingFlags.NonPublic;

    public const BindingFlags DeclaredInstance = AnyAccess | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    public const BindingFlags DeclaredStatic = AnyAccess | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>인스턴스와 정적을 모두 포함한, 형식이 직접 선언한 멤버.</summary>
    public const BindingFlags EveryDeclaredMember = DeclaredInstance | DeclaredStatic;

    /// <summary>record class와 record struct 모두 컴파일러 합성 멤버로 알아본다(BR-25).</summary>
    public static bool IsCompilerRecord(Type type) =>
        type.IsClass ? HasSynthesizedClone(type) : type.IsValueType && HasSynthesizedPrintMembers(type);

    public static bool IsDelegate(Type type) => typeof(Delegate).IsAssignableFrom(type);

    /// <summary>init 전용이 아닌 setter(접근 수준 무관). 없으면 null.</summary>
    public static MethodInfo? WritableSetter(PropertyInfo property) =>
        property.GetSetMethod(nonPublic: true) is { } setter && !HasInitAccessor(setter) ? setter : null;

    private static bool HasSynthesizedClone(Type type) =>
        type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;

    private static bool HasSynthesizedPrintMembers(Type type) =>
        type.GetMethod("PrintMembers", DeclaredInstance, [typeof(StringBuilder)]) is not null;

    /// <summary>init 접근자는 반환 매개변수의 필수 수정자 IsExternalInit로만 구별된다.</summary>
    private static bool HasInitAccessor(MethodInfo setter)
    {
        var modifiers = setter.ReturnParameter.GetRequiredCustomModifiers();
        return Array.IndexOf(modifiers, typeof(IsExternalInit)) >= 0;
    }
}
