namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 현재 RPC 문서에 대한 프로세스별 보고 결과. 적용·거부·불일치 세 집합을 PID로 구분한다.
/// 한 프로세스는 세 집합 중 하나에만 있다. 여러 스레드가 부르는 쪽(RpcApplyTracker)이 잠금을 잡고 쓴다.
/// </summary>
internal sealed class RpcApplySets
{
    private readonly Dictionary<long, RpcProcess> _applied = [];
    private readonly Dictionary<long, (RpcProcess Process, string Reason)> _rejected = [];
    private readonly Dictionary<long, RpcProcess> _mismatched = [];

    public IReadOnlyList<RpcProcess> Applied => Sorted(_applied.Values);

    public IReadOnlyList<RpcProcess> Mismatched => Sorted(_mismatched.Values);

    public IReadOnlyList<RpcProcess> Rejected => Sorted(_rejected.Values.Select(item => item.Process));

    /// <summary>거부 집합에서 PID가 가장 작은 프로세스의 이유. 입력이 같으면 사유도 늘 같게 하려는 것이다. 비어 있으면 null.</summary>
    public string? SmallestPidRejectReason =>
        _rejected.Count == 0 ? null : _rejected[_rejected.Keys.Min()].Reason;

    public void MarkApplied(RpcProcess process)
    {
        Forget(process.ProcessId);
        _applied[process.ProcessId] = process;
    }

    public void MarkRejected(RpcProcess process, string reason)
    {
        Forget(process.ProcessId);
        _rejected[process.ProcessId] = (process, reason);
    }

    public void MarkMismatched(RpcProcess process)
    {
        Forget(process.ProcessId);
        _mismatched[process.ProcessId] = process;
    }

    public void Forget(long processId)
    {
        _applied.Remove(processId);
        _rejected.Remove(processId);
        _mismatched.Remove(processId);
    }

    public void Clear()
    {
        _applied.Clear();
        _rejected.Clear();
        _mismatched.Clear();
    }

    /// <summary>PID가 같고 이름이 대소문자 무시로 같은 프로세스가 세 집합 중 어디에든 있는지.</summary>
    public bool Contains(RpcProcess process) =>
        Matches(_applied.GetValueOrDefault(process.ProcessId), process)
        || Matches(_mismatched.GetValueOrDefault(process.ProcessId), process)
        || Matches(_rejected.TryGetValue(process.ProcessId, out var rejected) ? rejected.Process : null, process);

    private static bool Matches(RpcProcess? known, RpcProcess process) =>
        known is not null && string.Equals(known.Name, process.Name, StringComparison.OrdinalIgnoreCase);

    private static List<RpcProcess> Sorted(IEnumerable<RpcProcess> processes) => [.. processes.OrderBy(process => process.ProcessId)];
}
