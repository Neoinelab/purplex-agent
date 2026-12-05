using System.Security.Principal;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>지금 프로세스 토큰의 사용자 SID를 읽는다. 읽을 수 없으면 빈 글자라서 어느 계정과도 같지 않다.</summary>
public sealed class WindowsRunningAccount : IRunningAccount
{
    public string Sid
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User?.Value ?? string.Empty;
        }
    }
}
