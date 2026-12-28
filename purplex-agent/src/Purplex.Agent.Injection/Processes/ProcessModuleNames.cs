using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>열린 프로세스의 모듈 파일 이름을 읽는다. 필터로 32비트·64비트·전체를 고른다.</summary>
internal static class ProcessModuleNames
{
    public const uint ListModules32Bit = 0x01;
    public const uint ListModules64Bit = 0x02;
    public const uint ListModulesAll = 0x03;
    private const int MaxAttempts = 4;

    public static ModuleList Read(SafeProcessHandle process, uint filter)
    {
        var (modules, errorCode) = Handles(process, filter);
        return modules is null ? new ModuleList(null, errorCode) : new ModuleList(NamesOf(process, modules), 0);
    }

    /// <summary>모듈 핸들 목록. 실패하면 목록 대신 오류 코드를 돌려준다.</summary>
    public static unsafe (nint[]? Modules, int ErrorCode) Handles(SafeProcessHandle process, uint filter)
    {
        var modules = new nint[1024];
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            uint needed;
            fixed (nint* buffer = modules)
            {
                if (!ProbeNativeMethods.K32EnumProcessModulesEx(process, buffer, (uint)(modules.Length * sizeof(nint)), out needed, filter))
                {
                    return (null, System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                }
            }

            var count = (int)(needed / (uint)sizeof(nint));
            if (count <= modules.Length)
            {
                return (modules[..count], 0);
            }

            modules = new nint[count + 64];
        }

        return (null, 0x0000012B);
    }

    /// <summary>모듈 하나의 파일 이름. 읽지 못하면 null이다.</summary>
    public static unsafe string? NameOf(SafeProcessHandle process, nint module)
    {
        const int Capacity = 260;
        var name = stackalloc char[Capacity];
        var length = ProbeNativeMethods.K32GetModuleBaseNameW(process, module, name, Capacity);
        return length > 0 ? new string(name, 0, (int)length) : null;
    }

    private static List<string> NamesOf(SafeProcessHandle process, nint[] modules) =>
        modules.Select(module => NameOf(process, module)).OfType<string>().ToList();
}
