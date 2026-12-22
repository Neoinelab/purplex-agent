using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Core.Probing;

/// <summary>
/// 조사 결과를 캐시와 상태 사유에 반영한다(RPC-002 3.3~3.6절). 조사 작업이 조사를 마칠 때만 부른다.
/// 쓰는 쪽(조사 작업)은 하나뿐이지만, 상태를 읽는 쪽이 있으므로 사유 모음과 추적기는 각자 잠금을 가진 것을 쓴다.
/// </summary>
public sealed class ProbeOutcomeRecorder
{
    private readonly StatusReasons _reasons;
    private readonly RpcApplyTracker _tracker;
    private readonly TimeProvider _clock;
    private readonly ConfirmedGapTracker _gaps = new();
    private readonly InjectedComparison _comparison = new();
    private HashSet<RpcProcess> _tracedInjected = new(ProcessIdentityComparer.Instance);

    public ProbeOutcomeRecorder(StatusReasons reasons, RpcApplyTracker tracker, TimeProvider clock)
    {
        _reasons = reasons;
        _tracker = tracker;
        _clock = clock;
    }

    public InjectionProbeCache Cache { get; } = new();

    /// <summary>있으면 확정 공백 사유에 시도 수를 덧붙인다(PORTAL-004 BR-49).</summary>
    public RpcAttemptLedger? Attempts { get; init; }

    /// <summary>있으면 주입할 수 없는 프로세스를 경고 로그에 남긴다(PORTAL-004 BR-42).</summary>
    public UninjectableProcessWarnings? Uninjectable { get; init; }

    /// <summary>있으면 조사마다 분류별 수, 주입됨 집합의 변화, 적용 보고 비교 결과를 진단으로 남긴다.</summary>
    public IDiagnosticTrace? Trace { get; init; }

    public void Record(ScanResult result)
    {
        Cache.Replace(result, _clock.GetUtcNow());
        var confirmedGaps = _gaps.Observe(result);
        if (result.Succeeded)
        {
            RecordSuccess(result, confirmedGaps);
        }
        else
        {
            _comparison.Failed();
            _reasons.Set(StatusReasonSlot.RpcInjectionStatusUnknown, InjectionReasonTexts.StatusUnknown(result.FailureReason ?? string.Empty));
            _reasons.Clear(StatusReasonSlot.RpcNotInjected);
        }
    }

    private void RecordSuccess(ScanResult result, IReadOnlyList<RpcProcess> confirmedGaps)
    {
        _reasons.Clear(StatusReasonSlot.RpcInjectionStatusUnknown);
        Uninjectable?.ObserveScan(result);
        if (confirmedGaps.Count > 0)
        {
            _reasons.Set(StatusReasonSlot.RpcNotInjected, InjectionReasonTexts.NotInjected(confirmedGaps, AttemptNotes(result)));
        }
        else
        {
            _reasons.Clear(StatusReasonSlot.RpcNotInjected);
        }

        // 판단을 부르지 않는 경우는 InjectedComparison이 null로 알려 준다. 부르지 않으면 지금의 적용 보고 없음 결과가 그대로 남는다.
        // 문서는 한 번만 읽고, 반영할 때 추적기가 같은 일련번호인지 잠금 안에서 다시 확인한다.
        var current = _tracker.Current;
        var target = _comparison.Compare(result.Of(ProcessClass.Injected), current);
        TraceScan(result, current, target);
        if (target is not null && current is not null)
        {
            _tracker.UpdateMissingIfCurrent(current.Sequence, target);
        }
    }

    // 보고 없음 판단이 어떤 입력에서 나왔는지 로그만으로 따라갈 수 있게 한다. 주입됨 집합은 바뀐 부분만 적어 줄 수를 줄인다.
    private void TraceScan(ScanResult result, RpcPublishedDocument? current, IReadOnlyList<RpcProcess>? target)
    {
        if (Trace is null)
        {
            return;
        }

        var injected = result.Of(ProcessClass.Injected);
        var added = injected.Where(process => !_tracedInjected.Contains(process)).ToList();
        var removed = _tracedInjected.Where(process => !injected.Contains(process, ProcessIdentityComparer.Instance)).ToList();
        _tracedInjected = new HashSet<RpcProcess>(injected, ProcessIdentityComparer.Instance);
        Trace.Write(
            $"RPC 진단: 조사 결과 (주입됨 {Count(injected.Count)}, 안 들어감 {Count(result.CountOf(ProcessClass.Missing))}, 보호됨 {Count(result.CountOf(ProcessClass.Protected))}, 32비트 {Count(result.CountOf(ProcessClass.Wow64))}, 읽을 수 없음 {Count(result.CountOf(ProcessClass.Unreadable))}) 새로 주입됨 [{Names(added)}] 사라짐 [{Names(removed)}]");
        if (current is null)
        {
            Trace.Write("RPC 진단: 현재 문서가 없어 적용 보고를 비교하지 않았습니다");
        }
        else if (target is null)
        {
            Trace.Write($"RPC 진단: 이번 조사는 적용 보고를 비교하지 않았습니다 (직전 조사가 없거나 문서가 바뀜, 일련번호 {current.Sequence.ToString(CultureInfo.InvariantCulture)})");
        }
        else
        {
            var missing = _tracker.FindMissing(target);
            Trace.Write(
                $"RPC 진단: 적용 보고 비교 (일련번호 {current.Sequence.ToString(CultureInfo.InvariantCulture)}, 두 번 연속 주입됨 {Count(target.Count)}, 보고 없음 {Count(missing.Count)}) [{Names(missing)}]");
        }
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Names(IEnumerable<RpcProcess> processes) =>
        string.Join(", ", processes.Select(process => $"{process.Name}({process.ProcessId.ToString(CultureInfo.InvariantCulture)})"));

    // 시도 기록은 PID와 생성 시각으로 맞춘다. 시도하지 않은 프로세스는 담지 않는다. 실패한 시도에는 이유를 덧붙인다.
    private Dictionary<long, string> AttemptNotes(ScanResult result)
    {
        var notes = new Dictionary<long, string>();
        foreach (var item in result.Classified(ProcessClass.Missing))
        {
            if (item.CreationTime is { } time && Attempts?.Find(item.Process.ProcessId, time) is { Attempts: > 0 } entry)
            {
                notes[item.Process.ProcessId] = InjectionReasonTexts.AttemptNote(entry);
            }
        }

        return notes;
    }
}
