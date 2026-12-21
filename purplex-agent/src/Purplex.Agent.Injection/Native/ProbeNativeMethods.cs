using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Injection.Native;

/// <summary>주입 조사가 쓰는 읽기 전용 OS 호출. 쓰기·스레드 만들기 호출은 여기에 두지 않는다(RPC-002 5절).</summary>
internal static partial class ProbeNativeMethods
{
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWow64Process(SafeProcessHandle process, [MarshalAs(UnmanagedType.Bool)] out bool wow64);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetExitCodeProcess(SafeProcessHandle process, out uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32FirstW(SafeFileHandle snapshot, ref ProcessEntryRaw entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32NextW(SafeFileHandle snapshot, ref ProcessEntryRaw entry);

    // metrics:allow-params K32EnumProcessModulesEx의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool K32EnumProcessModulesEx(SafeProcessHandle process, nint* modules, uint size, out uint needed, uint filter);

    // metrics:allow-params K32GetModuleBaseNameW의 OS 시그니처가 인자 4개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static unsafe partial uint K32GetModuleBaseNameW(SafeProcessHandle process, nint module, char* name, uint size);

    // metrics:allow-params K32GetModuleFileNameExW의 OS 시그니처가 인자 4개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static unsafe partial uint K32GetModuleFileNameExW(SafeProcessHandle process, nint module, char* path, uint size);

    // metrics:allow-params NtQueryInformationProcess의 OS 시그니처가 인자 5개다
    [LibraryImport("ntdll.dll")]
    internal static partial int NtQueryInformationProcess(SafeProcessHandle process, int informationClass, out byte information, uint length, out uint returned);

    [LibraryImport("ntdll.dll")]
    internal static partial uint RtlNtStatusToDosError(int status);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetProcessMitigationPolicy(SafeProcessHandle process, int policy, out uint buffer, nuint length);
}

/// <summary>PROCESSENTRY32W와 같은 배치. 이미지 이름은 OS가 준 글자 그대로다.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ProcessEntryRaw
{
    public uint Size;
    public uint Usage;
    public uint ProcessId;
    public nuint DefaultHeapId;
    public uint ModuleId;
    public uint ThreadCount;
    public uint ParentProcessId;
    public int PriorityClassBase;
    public uint Flags;
    public fixed char ExeFile[260];
}
