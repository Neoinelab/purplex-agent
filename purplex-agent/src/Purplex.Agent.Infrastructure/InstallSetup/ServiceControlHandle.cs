using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>서비스 관리자와 서비스의 핸들. 놓을 때 CloseServiceHandle을 부른다.</summary>
internal sealed class ServiceControlHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public ServiceControlHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => ServiceStatusNativeMethods.CloseServiceHandle(handle);
}
