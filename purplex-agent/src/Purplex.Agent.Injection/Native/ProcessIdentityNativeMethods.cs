using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Injection.Native;

/// <summary>프로세스 생성 시각과 읽기 전용 토큰 정보를 얻는 Windows 경계다.</summary>
internal static partial class ProcessIdentityNativeMethods
{
    // metrics:allow-params GetProcessTimes의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

    // metrics:allow-params GetTokenInformation의 OS 시그니처가 인자 5개다
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetTokenInformation(SafeAccessTokenHandle token, int kind, nint buffer, int length, out int needed);
}

[StructLayout(LayoutKind.Sequential)]
internal struct TokenGroupRaw
{
    public nint Sid;
    public uint Attributes;
}

[StructLayout(LayoutKind.Sequential)]
internal struct TokenGroupsRaw
{
    public uint Count;
    public TokenGroupRaw First;
}
