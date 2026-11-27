using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>제거 표시를 알아내는 방법은 Phase 8이 정한다. 그 전까지는 늘 "제거 아님"이다(BR-58).</summary>
public sealed class NoUninstallState : IUninstallState
{
    public bool IsUninstalling => false;
}
