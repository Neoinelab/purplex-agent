namespace Purplex.Agent.Core.Events;

/// <summary>
/// RPC 파이프 줄 처리부터 메모리 큐에 넣기까지(RPC-001 BR-34). 관리 이벤트를 먼저 처리한다.
/// 줄 받기는 연결마다 <see cref="RpcEventIntake"/>가 맡으므로 여기서는 쌓인 이벤트만 처리한다.
/// </summary>
public sealed class RpcEventProducer
{
    private readonly RpcEventIntake _intake;
    private readonly RpcEventStages _stages;
    private readonly EventMemoryQueue _queue;

    public RpcEventProducer(RpcEventIntake intake, RpcEventStages stages, EventMemoryQueue queue)
    {
        _intake = intake;
        _stages = stages;
        _queue = queue;
    }

    /// <summary>버퍼에 쌓인 이벤트를 모두 처리하고 처리한 수를 돌려준다.</summary>
    public int ProcessAvailable() => EntryDrain.Run(_intake, OnManagement, OnCall);

    private void OnManagement(RpcEventEntry entry)
    {
        var normalized = EventNormalizer.Normalize(entry, _stages.AgentId);
        if (EventOperations.CarriesStatus(entry.Operation))
        {
            normalized = normalized with { Status = _stages.Status.Current() };
        }

        if (entry.Operation == "dll_counters")
        {
            RpcCounterWarning.Check(entry, _stages.CounterLog);
            _stages.Counters.DllLosses.Observe(entry.ProcessId, entry.EventsLost, entry.OtherLost);
            _queue.Enqueue(EventMessageIds.Assign(normalized));
            return;
        }

        if (entry.Operation == "protection_added")
        {
            _stages.Counters.DllLosses.Started(entry.ProcessId, entry.Timestamp);
        }

        ReportSafely(entry);
        _queue.Enqueue(EventMessageIds.Assign(normalized));
    }

    // 보고 처리 실패가 이벤트 전달을 막지 않게 한다. 상태 표시용 판단이 틀어져도 이벤트는 흘려보낸다.
    private void ReportSafely(RpcEventEntry entry)
    {
        try
        {
            _stages.Reports.HandleReport(entry);
        }
        catch (Exception exception)
        {
            _stages.Log.Error($"RPC 적용 보고 처리 중 오류가 났습니다 ({entry.Operation}): {exception.GetType().Name}");
        }
    }

    private void OnCall(RpcEventEntry entry)
    {
        var normalized = EventNormalizer.Normalize(entry, _stages.AgentId);
        if (!_stages.Throttle.TryPass())
        {
            return;
        }

        _stages.HashWatch.Check(entry.RulesetHash);
        _queue.Enqueue(EventMessageIds.Assign(normalized));
        _stages.Counters.RecordGeneral(normalized.Verdict == "block");
    }
}
