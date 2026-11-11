using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>경로 조회는 최소 권한으로 하고 읽을 수 없는 프로세스는 후보에서 뺀다.</summary>
internal static class WindowsProcessCatalog
{
    public static IReadOnlyList<ProcessInfo> List()
    {
        var (entries, errorCode) = ProcessQueries.Enumerate(CancellationToken.None);
        if (entries is null)
        {
            throw ProcessQueries.ListFailure(errorCode);
        }

        var found = new List<ProcessInfo>();
        foreach (var (id, _) in entries)
        {
            using var handle = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryLimited, false, id);
            if (handle.IsInvalid)
            {
                continue;
            }

            var path = ProcessQueries.ReadImagePath(handle);
            if (path is not null)
            {
                found.Add(new ProcessInfo(id, path));
            }
        }

        return found;
    }

    public static ModuleList ReadModules(int processId) =>
        ProcessQueries.ReadModules(processId, ProcessModuleNames.ListModulesAll);
}
