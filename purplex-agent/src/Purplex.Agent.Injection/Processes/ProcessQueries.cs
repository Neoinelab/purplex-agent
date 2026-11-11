using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>프로세스 목록·이미지 경로·모듈 이름 읽기를 한 곳에 둔다. LDAP 주입과 RPC 조사 어댑터가 함께 쓴다(RPC-002 BR-33).</summary>
internal static class ProcessQueries
{
    public const uint QueryLimited = 0x1000;
    public const uint QueryAndRead = 0x0410;
    private const uint SnapshotProcess = 0x2;
    private const int ProcessProtectionInformation = 61;

    /// <summary>프로세스 번호와 OS가 준 이미지 이름. 실패하면 목록 대신 오류 코드를 돌려준다.</summary>
    public static unsafe (List<(int Id, string Name)>? Entries, int ErrorCode) Enumerate(CancellationToken cancellationToken)
    {
        using var snapshot = ProbeNativeMethods.CreateToolhelp32Snapshot(SnapshotProcess, 0);
        if (snapshot.IsInvalid)
        {
            return (null, Marshal.GetLastWin32Error());
        }

        var entries = new List<(int, string)>();
        var raw = new ProcessEntryRaw { Size = (uint)sizeof(ProcessEntryRaw) };
        var more = ProbeNativeMethods.Process32FirstW(snapshot, ref raw);
        if (!more)
        {
            return (null, Marshal.GetLastWin32Error());
        }

        while (more)
        {
            cancellationToken.ThrowIfCancellationRequested();
            entries.Add(((int)raw.ProcessId, new string(raw.ExeFile)));
            more = ProbeNativeMethods.Process32NextW(snapshot, ref raw);
        }

        return (entries, 0);
    }

    public static unsafe string? ReadImagePath(SafeProcessHandle process)
    {
        var path = new char[32768];
        var length = (uint)path.Length;
        fixed (char* pointer = path)
        {
            return ProcessNativeMethods.QueryFullProcessImageNameW(process, 0, pointer, ref length)
                ? new string(path, 0, checked((int)length))
                : null;
        }
    }

    /// <summary>모듈 읽기용 권한으로 프로세스를 열어 모듈 이름을 읽는다. 필터는 EnumProcessModulesEx 값이다.</summary>
    public static ModuleList ReadModules(int processId, uint filter)
    {
        using var readable = ProcessNativeMethods.OpenProcess(QueryAndRead, false, processId);
        return readable.IsInvalid
            ? new ModuleList(null, Marshal.GetLastWin32Error())
            : ProcessModuleNames.Read(readable, filter);
    }

    /// <summary>열린 핸들의 보호 수준을 읽는다. 실패 코드는 NTSTATUS를 Win32 오류 코드로 바꾼 값이다(LDAP-004 BR-10).</summary>
    public static ProtectionRead ReadProtection(SafeProcessHandle process)
    {
        var status = ProbeNativeMethods.NtQueryInformationProcess(process, ProcessProtectionInformation, out var level, 1, out _);
        if (status < 0)
        {
            return ProtectionRead.Unknown(checked((int)ProbeNativeMethods.RtlNtStatusToDosError(status)));
        }

        return level != 0 ? ProtectionRead.Yes : ProtectionRead.No;
    }

    public static Win32Exception ListFailure(int errorCode) => new(errorCode);
}
