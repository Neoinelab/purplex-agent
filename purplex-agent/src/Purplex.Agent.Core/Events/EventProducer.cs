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
        var processed = 0;
        while (_intake.TryTakeManagement(out var management) && management is not null)
        {
            ProcessManagement(management);
            processed++;
        }

        while (_intake.TryTakeGeneral(out var general) && general is not null)
        {
            ProcessGeneral(general);
            processed++;
        }

        return processed;
    }

    private void ProcessManagement(LdapEventEntry entry)
    {
        var normalized = EventNormalizer.Normalize(entry, _stages.AgentId);
        if (EventOperations.CarriesStatus(entry.Operation))
        {
            normalized = normalized with { Status = _stages.Status.Current() };
        }
        else
        {
            _stages.Reports.HandleReport(entry);
        }

        NotifyProtection(entry);
        _queue.Enqueue(normalized);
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
        _queue.Enqueue(normalized);
        _stages.RecentEvents.Append(normalized);
        _stages.Counters.RecordGeneral(normalized.Verdict == "block");
    }
}
