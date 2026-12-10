using System.ComponentModel;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>서비스 관리자에게 중지와 시작을 요청한다. 중지는 60초까지 기다린다.</summary>
public sealed class WindowsAgentServiceRestarter : IAgentServiceRestarter
{
    private const uint ConnectAccess = 0x0001;
    private const uint QueryStartStopAccess = 0x0004 | 0x0010 | 0x0020;
    private const uint StopControl = 1;
    private const uint StoppedState = 1;
    private const int ServiceDoesNotExist = 1060;
    private const int PollMilliseconds = 500;
    private const int PollCount = 120;

    private readonly string _serviceName;

    public WindowsAgentServiceRestarter(string serviceName)
    {
        _serviceName = serviceName;
    }

    public ServiceRestartResult Restart()
    {
        using var manager = ServiceStatusNativeMethods.OpenSCManagerW(null, null, ConnectAccess);
        if (manager.IsInvalid)
        {
            throw LastError();
        }

        using var service = ServiceStatusNativeMethods.OpenServiceW(manager, _serviceName, QueryStartStopAccess);
        if (service.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            return error == ServiceDoesNotExist ? ServiceRestartResult.NotRunning : throw new Win32Exception(error);
        }

        if (State(service) == StoppedState)
        {
            return ServiceRestartResult.NotRunning;
        }

        if (!ServiceControlNativeMethods.ControlService(service, StopControl, out _))
        {
            throw LastError();
        }

        WaitUntilStopped(service);
        return ServiceControlNativeMethods.StartServiceW(service, 0, 0) ? ServiceRestartResult.Restarted : throw LastError();
    }

    private static void WaitUntilStopped(ServiceControlHandle service)
    {
        for (var attempt = 0; attempt < PollCount; attempt++)
        {
            if (State(service) == StoppedState)
            {
                return;
            }

            Thread.Sleep(PollMilliseconds);
        }

        throw new TimeoutException("서비스가 60초 안에 멈추지 않았습니다");
    }

    private static uint State(ServiceControlHandle service) =>
        ServiceStatusNativeMethods.QueryServiceStatus(service, out var status) ? status.CurrentState : throw LastError();

    private static Win32Exception LastError() => new(Marshal.GetLastWin32Error());
}
