using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>
/// 주입 조사를 위한 프로세스 정보 읽기(RPC-002 3.1절, 5절). 읽기 권한으로만 프로세스를 열고, 판단은 하지 않는다.
/// 경로·보호·WOW64는 <c>PROCESS_QUERY_LIMITED_INFORMATION</c>, 모듈 목록만 <c>PROCESS_QUERY_INFORMATION | PROCESS_VM_READ</c>를 쓴다.
/// </summary>
public sealed class WindowsProcessInfoPort : IProcessInfoPort
{
    private const int InvalidParameter = 87;
    private const uint StillActive = 259;

    public ProcessListing ListProcesses(CancellationToken cancellationToken)
    {
        var (entries, errorCode) = ProcessQueries.Enumerate(cancellationToken);
        return entries is null
            ? new ProcessListing(null, errorCode)
            : new ProcessListing(entries.ConvertAll(entry => new ProcessEntry(entry.Id, entry.Name)), 0);
    }

    public ProcessDetail ReadDetail(int processId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var limited = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryLimited, false, processId);
        if (limited.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            return error == InvalidParameter ? ProcessDetail.Gone : new ProcessDetail { Modules = new ModuleList(null, error) };
        }

        if (HasExited(limited))
        {
            return ProcessDetail.Gone;
        }

        var wow64 = ReadWow64(limited);
        var filter = wow64 == true ? ProcessModuleNames.ListModules32Bit : ProcessModuleNames.ListModules64Bit;
        var modules = ProcessQueries.ReadModules(processId, filter);
        if (modules.Names is null && HasExited(limited))
        {
            return ProcessDetail.Gone;
        }

        return new ProcessDetail
        {
            ImagePath = ProcessQueries.ReadImagePath(limited),
            IsProtected = ReadProtected(limited, processId),
            IsWow64 = wow64,
            CreationTime = ProcessIdentityQueries.ReadCreationTime(limited),
            CanReceiveRules = ProcessIdentityQueries.ReadRuleAccess(limited),
            Modules = modules,
        };
    }

    private static bool HasExited(SafeProcessHandle process) =>
        ProbeNativeMethods.GetExitCodeProcess(process, out var code) && code != StillActive;

    private static bool? ReadWow64(SafeProcessHandle process) =>
        ProbeNativeMethods.IsWow64Process(process, out var wow64) ? wow64 : null;

    // 보호 프로세스(PPL)이거나 Microsoft 서명 DLL만 허용하는 프로세스는 둘 다 DLL을 주입할 수 없어 같은 "보호"로 다룬다.
    private static bool? ReadProtected(SafeProcessHandle process, int processId)
    {
        var level = ProcessQueries.ReadProtection(process).IsProtected;
        return level is true ? true : ProcessQueries.CombineBlocked(level, ProcessQueries.ReadSignatureRestricted(processId));
    }
}
