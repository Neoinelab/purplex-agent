using System.Reflection;
using System.Reflection.Emit;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// IL 명령 하나. Operand는 토큰·지역 변수 번호, 분기면 절대 대상 오프셋이다.
/// </summary>
internal readonly record struct IlInstruction(int Offset, OpCode Code, int Operand);

/// <summary>
/// 메서드 본문 IL을 명령 목록으로 읽는다. System.Reflection.Metadata 없이 리플렉션만 쓰려고(BR-47) OpCodes 표를 직접 만든다.
/// </summary>
internal static class IlReader
{
    private static readonly Dictionary<short, OpCode> CodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(c => c.Value);

    public static IReadOnlyList<IlInstruction> Read(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            return [];
        }

        var result = new List<IlInstruction>();
        var position = 0;
        while (position < il.Length)
        {
            var offset = position;
            int value = il[position++];
            if (value == 0xFE)
            {
                value = 0xFE00 | il[position++];
            }

            var code = CodesByValue[unchecked((short)value)];
            var (operand, size) = ReadOperand(code.OperandType, il, position);
            position += size;
            result.Add(new IlInstruction(offset, code, operand));
        }

        return result;
    }

    /// <summary>토큰을 쓰는 명령이면 메서드 문맥(제네릭 인수)으로 풀어 멤버를 돌려준다.</summary>
    public static MemberInfo? ResolveToken(MethodBase method, IlInstruction instruction)
    {
        var kind = instruction.Code.OperandType;
        if (kind is not (OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineType))
        {
            return null;
        }

        var typeArgs = method.DeclaringType is { IsGenericType: true } owner ? owner.GetGenericArguments() : null;
        var methodArgs = method is MethodInfo { IsGenericMethod: true } generic ? generic.GetGenericArguments() : null;
        return method.Module.ResolveMember(instruction.Operand, typeArgs, methodArgs);
    }

    private static (int Operand, int Size) ReadOperand(OperandType kind, byte[] il, int at) => kind switch
    {
        OperandType.InlineNone => (0, 0),
        OperandType.ShortInlineBrTarget => (at + 1 + (sbyte)il[at], 1),
        OperandType.ShortInlineI or OperandType.ShortInlineVar => (il[at], 1),
        OperandType.InlineVar => (BitConverter.ToUInt16(il, at), 2),
        OperandType.InlineBrTarget => (at + 4 + BitConverter.ToInt32(il, at), 4),
        OperandType.InlineI8 or OperandType.InlineR => (0, 8),
        OperandType.InlineSwitch => (0, 4 + (4 * BitConverter.ToInt32(il, at))),
        _ => (BitConverter.ToInt32(il, at), 4),
    };
}
