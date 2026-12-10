using Purplex.Agent.Core.Applying;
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
        if (target is not null && current is not null)
        {
            _tracker.UpdateMissingIfCurrent(current.Sequence, target);
        }
    }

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
