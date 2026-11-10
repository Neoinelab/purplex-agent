using System.ComponentModel;
using System.Diagnostics;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>경로 조회는 최소 권한으로 하고 읽을 수 없는 프로세스는 후보에서 뺀다.</summary>
internal static class WindowsProcessCatalog
{
    public static unsafe IReadOnlyList<ProcessInfo> List()
    {
        var found = new List<ProcessInfo>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            using (var handle = ProcessNativeMethods.OpenProcess(0x1000, false, process.Id))
            {
                if (handle.IsInvalid)
                {
                    continue;
                }

                var path = new char[32768];
                var length = (uint)path.Length;
                fixed (char* pointer = path)
                {
                    if (ProcessNativeMethods.QueryFullProcessImageNameW(handle, 0, pointer, ref length))
                    {
                        found.Add(new ProcessInfo(process.Id, new string(path, 0, checked((int)length))));
                    }
                }
            }
        }

        return found;
    }

    public static ModuleList ReadModules(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return new ModuleList(process.Modules.Cast<ProcessModule>().Select(module => module.ModuleName).ToArray(), 0);
        }
        catch (Win32Exception exception)
        {
            return new ModuleList(null, exception.NativeErrorCode);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new ModuleList(null, 87);
        }
    }
}
