using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>
/// 열린 프로세스의 모듈 전체 경로를 빠짐없이 읽는다. 이름 하나라도 못 읽으면 목록을 다시 읽고,
/// 끝까지 못 읽으면 실패다. 빠진 항목이 있는 목록은 "그 DLL이 없다"는 잘못된 판단을 만든다.
/// </summary>
internal static class ProcessModulePaths
{
    private const int MaxAttempts = 4;
    private const int PathCapacity = 32768;

    public static (IReadOnlyList<string>? Paths, int ErrorCode) Read(SafeProcessHandle process)
    {
        var errorCode = 0;
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var (modules, listError) = ProcessModuleNames.Handles(process, ProcessModuleNames.ListModulesAll);
            if (modules is null)
            {
                errorCode = listError;
                continue;
            }

            var (paths, nameError) = PathsOf(process, modules);
            if (paths is not null)
            {
                return (paths, 0);
            }

            errorCode = nameError;
        }

        return (null, errorCode);
    }

    private static unsafe (List<string>? Paths, int ErrorCode) PathsOf(SafeProcessHandle process, nint[] modules)
    {
        var paths = new List<string>(modules.Length);
        var path = new char[PathCapacity];
        fixed (char* pointer = path)
        {
            foreach (var module in modules)
            {
                var length = ProbeNativeMethods.K32GetModuleFileNameExW(process, module, pointer, PathCapacity);
                if (length == 0)
                {
                    return (null, Marshal.GetLastWin32Error());
                }

                paths.Add(new string(pointer, 0, (int)length));
            }
        }

        return (paths, 0);
    }
}
