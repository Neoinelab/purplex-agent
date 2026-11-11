using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>직전 성공 조사의 missing 집합을 기억해 두 번 연속 빠진 프로세스(확정 공백)를 가려낸다(RPC-002 3.4절). 보고만 하고 주입하지 않는다(BR-16).</summary>
public sealed class ConfirmedGapTracker
{
    private HashSet<RpcProcess> _previousMissing = new(ProcessIdentityComparer.Instance);

    /// <summary>조사 실패면 기억을 비우고 확정 공백은 없다(BR-15).</summary>
    public IReadOnlyList<RpcProcess> Observe(ScanResult result)
    {
        if (!result.Succeeded)
        {
            _previousMissing = new HashSet<RpcProcess>(ProcessIdentityComparer.Instance);
            return [];
        }

        var missing = result.Of(ProcessClass.Missing);
        var confirmed = missing.Where(_previousMissing.Contains).ToList();
        _previousMissing = new HashSet<RpcProcess>(missing, ProcessIdentityComparer.Instance);
        return confirmed;
    }
}
