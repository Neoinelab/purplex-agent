using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>서비스 상태 읽기에 쓰는 Windows 호출의 선언. 시작·중지 호출은 두지 않는다(INS-003 BR-19).</summary>
internal static partial class ServiceStatusNativeMethods
{
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial ServiceControlHandle OpenSCManagerW(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial ServiceControlHandle OpenServiceW(ServiceControlHandle manager, string name, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryServiceStatus(ServiceControlHandle service, out ServiceStatusRaw status);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseServiceHandle(nint handle);
}

/// <summary>SERVICE_STATUS와 같은 배치.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ServiceStatusRaw
{
    public uint ServiceType;
    public uint CurrentState;
    public uint ControlsAccepted;
    public uint Win32ExitCode;
    public uint ServiceSpecificExitCode;
    public uint CheckPoint;
    public uint WaitHint;
}
