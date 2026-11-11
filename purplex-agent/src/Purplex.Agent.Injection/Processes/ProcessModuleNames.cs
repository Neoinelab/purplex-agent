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

    public static unsafe ModuleList Read(SafeProcessHandle process, uint filter)
    {
        var modules = new nint[1024];
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            uint needed;
            fixed (nint* buffer = modules)
            {
                if (!ProbeNativeMethods.K32EnumProcessModulesEx(process, buffer, (uint)(modules.Length * sizeof(nint)), out needed, filter))
                {
                    return new ModuleList(null, System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                }
            }

            var count = (int)(needed / (uint)sizeof(nint));
            if (count <= modules.Length)
            {
                return new ModuleList(NamesOf(process, modules.AsSpan(0, count)), 0);
            }

            modules = new nint[count + 64];
        }

        return new ModuleList(null, 0x0000012B);
    }

    private static unsafe List<string> NamesOf(SafeProcessHandle process, ReadOnlySpan<nint> modules)
    {
        var names = new List<string>(modules.Length);
        var name = new char[260];
        fixed (char* pointer = name)
        {
            foreach (var module in modules)
            {
                var length = ProbeNativeMethods.K32GetModuleBaseNameW(process, module, pointer, (uint)name.Length);
                if (length > 0)
                {
                    names.Add(new string(name, 0, (int)length));
                }
            }
        }

        return names;
    }
}
