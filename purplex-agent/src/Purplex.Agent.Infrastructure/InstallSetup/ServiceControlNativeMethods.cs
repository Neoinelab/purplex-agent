using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>토큰 변경 뒤 서비스를 다시 시작할 때만 쓰는 호출(INS-002 BR-61). 제거 정리는 이 선언을 쓰지 않는다(INS-003 BR-19).</summary>
internal static partial class ServiceControlNativeMethods
{
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ControlService(ServiceControlHandle service, uint control, out ServiceStatusRaw status);

    // metrics:allow-params Windows 호출의 모양이다.
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool StartServiceW(ServiceControlHandle service, uint argumentCount, nint arguments);
}
