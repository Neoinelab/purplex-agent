using System.Reflection;
using System.Reflection.Emit;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// A10의 "할 일 없는 본문" 판정(BR-33). Debug 빌드의 nop와 "지역 변수에 저장 → 바로 다음으로 분기 → 다시 적재"를
/// 먼저 지워 Debug·Release 판정을 같게 만든다.
/// </summary>
internal static class HollowBodyPatterns
{
    public static bool IsHollow(MethodInfo method)
    {
        var code = Normalize(IlReader.Read(method));
        if (code.Count == 0)
        {
            return false;
        }

        return (code.Count == 1 && code[0].Code == OpCodes.Ret)
            || ReturnsCompletedTask(method, code)
            || OnlyThrowsNotImplemented(method, code);
    }

    private static bool ReturnsCompletedTask(MethodInfo method, List<IlInstruction> code) =>
        code.Count == 2
        && code[1].Code == OpCodes.Ret
        && IlReader.ResolveToken(method, code[0]) is MethodInfo { Name: "get_CompletedTask" } getter
        && getter.DeclaringType == typeof(Task);

    private static bool OnlyThrowsNotImplemented(MethodInfo method, List<IlInstruction> code)
    {
        var start = code.Count == 3 && code[0].Code == OpCodes.Ldstr ? 1 : 0;
        return code.Count - start == 2
            && code[start + 1].Code == OpCodes.Throw
            && code[start].Code == OpCodes.Newobj
            && IlReader.ResolveToken(method, code[start]) is ConstructorInfo ctor
            && ctor.DeclaringType == typeof(NotImplementedException);
    }

    private static List<IlInstruction> Normalize(IReadOnlyList<IlInstruction> instructions)
    {
        var meaningful = instructions.Where(i => i.Code != OpCodes.Nop).ToList();
        var result = new List<IlInstruction>();
        for (var i = 0; i < meaningful.Count; i++)
        {
            if (IsStoreBranchReload(meaningful, i))
            {
                i += 2;
                continue;
            }

            result.Add(meaningful[i]);
        }

        return result;
    }

    private static bool IsStoreBranchReload(List<IlInstruction> code, int at)
    {
        if (at + 2 >= code.Count)
        {
            return false;
        }

        var (store, branch, load) = (code[at], code[at + 1], code[at + 2]);
        return StoreSlot(store) is { } slot
            && LoadSlot(load) == slot
            && (branch.Code == OpCodes.Br || branch.Code == OpCodes.Br_S)
            && branch.Operand > branch.Offset
            && branch.Operand <= load.Offset;
    }

    /// <summary>stloc.0~3은 번호가 명령에, stloc.s·stloc은 피연산자에 있다.</summary>
    private static int? StoreSlot(IlInstruction instruction)
    {
        var value = instruction.Code.Value;
        if (value >= OpCodes.Stloc_0.Value && value <= OpCodes.Stloc_3.Value)
        {
            return value - OpCodes.Stloc_0.Value;
        }

        return instruction.Code == OpCodes.Stloc_S || instruction.Code == OpCodes.Stloc ? instruction.Operand : null;
    }

    private static int? LoadSlot(IlInstruction instruction)
    {
        var value = instruction.Code.Value;
        if (value >= OpCodes.Ldloc_0.Value && value <= OpCodes.Ldloc_3.Value)
        {
            return value - OpCodes.Ldloc_0.Value;
        }

        return instruction.Code == OpCodes.Ldloc_S || instruction.Code == OpCodes.Ldloc ? instruction.Operand : null;
    }
}
