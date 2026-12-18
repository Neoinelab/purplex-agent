namespace Purplex.Agent.Core.Events;

/// <summary>
/// 파이프 줄 받기부터 메모리 큐에 넣기까지(BR-79, 81). 관리 이벤트를 먼저 처리한다.
/// 적용 보고가 일반 이벤트에 밀려 늦으면 정상 배포가 시간 초과로 되돌려지기 때문이다.
/// </summary>
public sealed class EventProducer
{
    private readonly EventIntake _intake;
    private readonly EventStages _stages;
    private readonly EventMemoryQueue _queue;
    private readonly DllCounterWatch _counterWatch = new();

    public EventProducer(EventIntake intake, EventStages stages, EventMemoryQueue queue)
    {
        _intake = intake;
        _stages = stages;
        _queue = queue;
    }

    public void Accept(ReadOnlySpan<byte> line) => _intake.Accept(line);

    /// <summary>버퍼에 쌓인 이벤트를 모두 처리하고 처리한 수를 돌려준다.</summary>
    public int ProcessAvailable()
    {
        return EntryDrain.Run(_intake, ProcessManagement, ProcessGeneral);
    }

    private void ProcessManagement(LdapEventEntry entry)
    {
        var normalized = EventNormalizer.Normalize(entry, _stages.AgentId);
        if (entry.Operation == "dll_counters")
        {
            // 누적 수 보고는 적용 보고도 보호 알림도 아니므로 경고 판단 뒤 바로 큐에 넣는다(LDAP-004 BR-28).
            _counterWatch.Observe(entry, _stages.Log);
            _stages.Counters.DllLosses.Observe(0, entry.EventsLost, entry.OtherLost);
            _queue.Enqueue(EventMessageIds.Assign(normalized));
            return;
        }

        if (entry.Operation == "protection_added")
        {
            _counterWatch.Reset();
            _stages.Counters.DllLosses.Started(0, entry.Timestamp);
        }

        if (EventOperations.CarriesStatus(entry.Operation))
        {
            normalized = normalized with { Status = _stages.Status.Current() };
        }
        else
        {
            _stages.Reports.HandleReport(entry);
        }

        NotifyProtection(entry);
        _queue.Enqueue(EventMessageIds.Assign(normalized));
    }

    // 큐가 가득 차 이벤트가 버려져도 보호 판단은 이 알림으로 이미 전달된다. 알림 실패가 이벤트 처리를 막지 않게 잡는다.
    private void NotifyProtection(LdapEventEntry entry)
    {
        if (_stages.Protection is not { } sink)
        {
            return;
        }

        try
        {
            if (entry.Operation == "protection_added")
            {
                sink.OnProtectionAdded();
            }
            else if (entry.Operation == "protection_removed")
            {
                sink.OnProtectionRemoved(entry.Reason);
            }
        }
        catch (Exception exception)
        {
            _stages.Log?.Error($"보호 알림 처리 중 오류가 났습니다 ({entry.Operation}): {exception.GetType().Name}");
        }
    }

    private void ProcessGeneral(LdapEventEntry entry)
    {
        var normalized = EventNormalizer.Normalize(entry, _stages.AgentId);
        if (!_stages.Throttle.TryPass())
        {
            return;
        }

        _stages.HashWatch.Check(entry.RulesetHash);
        var item = EventMessageIds.Assign(_stages.Enrichment?.Enrich(normalized) ?? normalized);

        // 출력 순서는 메모리 큐, Windows 이벤트 로그 대기열, 최근 이벤트 파일이다(PIPE-001 BR-64).
        _queue.Enqueue(item);
        _stages.EventLog?.OnLdapEvent(item);
        _stages.RecentEvents.Append(item);
        _stages.Counters.RecordGeneral(normalized.Verdict == "block");
    }
}
