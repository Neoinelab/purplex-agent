using Microsoft.Extensions.Hosting.WindowsServices;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Injection.Processes;

/// <summary>서비스 모드가 아니면 포트를 한 번도 부르지 않는 두 번째 안전 잠금.</summary>
public sealed class ServiceLibraryLoad : IInjectionAttempt
{
    private readonly LibraryLoadAttempt _attempt;
    private readonly WindowsInjectionPort _port;

    public ServiceLibraryLoad(LibraryLoadAttempt attempt, WindowsInjectionPort port)
    {
        _attempt = attempt;
        _port = port;
    }

    public AttemptResult Run(InjectionRequest request)
    {
        if (!WindowsServiceHelpers.IsWindowsService())
        {
            return AttemptResult.Failure("서비스로 실행되지 않아 주입하지 않습니다", 0);
        }

        using var lifetime = _port.RetainAttempt();
        return _attempt.Run(request);
    }

    public ProtectionRead ReadProtection(InjectionRequest request) => _attempt.ReadProtection(request);
}
