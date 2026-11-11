using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>같은 프로세스인지 (PID, 이름)으로 본다. 이름은 대소문자를 무시한다(RPC-002 BR-14, BR-23).</summary>
internal sealed class ProcessIdentityComparer : IEqualityComparer<RpcProcess>
{
    public static ProcessIdentityComparer Instance { get; } = new();

    public bool Equals(RpcProcess? x, RpcProcess? y) =>
        x is not null && y is not null && x.ProcessId == y.ProcessId && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);

    public int GetHashCode(RpcProcess obj) => HashCode.Combine(obj.ProcessId, StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name));
}
