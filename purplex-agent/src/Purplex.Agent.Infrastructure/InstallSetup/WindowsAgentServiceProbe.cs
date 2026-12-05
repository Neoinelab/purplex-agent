using System.ComponentModel;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>서비스 관리자에게 상태만 묻는다(INS-003 BR-15). 연결과 상태 읽기 권한만 요청한다.</summary>
public sealed class WindowsAgentServiceProbe : IAgentServiceProbe
{
    private const uint ConnectAccess = 0x0001;
    private const uint QueryStatusAccess = 0x0004;
    private const uint StoppedState = 1;
    private const int ServiceDoesNotExist = 1060;

    private readonly string _serviceName;

    public WindowsAgentServiceProbe(string serviceName)
    {
        _serviceName = serviceName;
    }

    public AgentServiceState Read()
    {
        using var manager = ServiceStatusNativeMethods.OpenSCManagerW(null, null, ConnectAccess);
        if (manager.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        using var service = ServiceStatusNativeMethods.OpenServiceW(manager, _serviceName, QueryStatusAccess);
        if (service.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            return error == ServiceDoesNotExist ? AgentServiceState.Missing : throw new Win32Exception(error);
        }

        if (!ServiceStatusNativeMethods.QueryServiceStatus(service, out var status))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return status.CurrentState == StoppedState ? AgentServiceState.Stopped : AgentServiceState.Active;
    }
}
