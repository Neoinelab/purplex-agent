using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// DLL이 없는 RPC 프로세스의 항목(PORTAL-004 BR-37의 2~7줄, BR-39)을 PID마다 담는다.
/// 조사 결과가 있으면 missing 목록을, 없으면 시도 기록을 재료로 한다. 현재 문서를 적용한 프로세스는 담지 않는다.
/// </summary>
internal sealed class RpcAbsentDllItems
{
    private readonly RpcNotAppliedFacts _facts;
    private readonly Dictionary<long, NotInjectedItem> _found;

    public RpcAbsentDllItems(RpcNotAppliedFacts facts, Dictionary<long, NotInjectedItem> found)
    {
        _facts = facts;
        _found = found;
    }

    /// <summary>조사 뒤에 주입에 성공한 프로세스는 낡은 조사의 missing이므로 DLL이 있는 것으로 돌려준다.</summary>
    public List<RpcProcess> AddMissing(ProbeSnapshot probe)
    {
        var installed = new List<RpcProcess>();
        foreach (var item in probe.Result.Classified(ProcessClass.Missing))
        {
            var process = item.Process;
            if (Applied(process))
            {
                continue;
            }

            var entry = item.CreationTime is { } time ? _facts.Attempts?.Find(process.ProcessId, time) : null;
            if (entry is null)
            {
                var waiting = new RpcNotAppliedItems.Fact(NotAppliedReasons.Waiting, 0, "주입을 기다립니다");
                _found[process.ProcessId] = RpcNotAppliedItems.Item(process, waiting, probe.FirstSeenAt(process.ProcessId));
            }
            else if (entry is { ReleaseReason: null, Last: { Result.Succeeded: true } last } && last.EndedAt > probe.CompletedAt)
            {
                installed.Add(process);
            }
            else
            {
                Add(process, entry);
            }
        }

        return installed;
    }

    /// <summary>성공했고 해제 보고가 없는 프로세스는 DLL이 없다고 볼 근거가 없어 뺀다.</summary>
    public void AddRecorded()
    {
        foreach (var entry in _facts.Attempts?.Recorded ?? [])
        {
            if (entry is not { Last.Result.Succeeded: true, ReleaseReason: null } && !Applied(entry.Process))
            {
                Add(entry.Process, entry);
            }
        }
    }

    private bool Applied(RpcProcess process) => _facts.Apply.Applied.Any(applied => RpcNotAppliedItems.Same(applied, process));

    private void Add(RpcProcess process, RpcAttemptEntry entry)
    {
        var verdict = RpcMissingVerdict.Of(entry, retryAllowed: !_facts.ProbeOff);
        var at = entry.Last?.EndedAt ?? entry.SkippedAt ?? entry.ReleasedAt ?? default;
        _found[process.ProcessId] = RpcNotAppliedItems.Item(process, new RpcNotAppliedItems.Fact(verdict.Reason, entry.Attempts, verdict.Detail), at);
    }
}
