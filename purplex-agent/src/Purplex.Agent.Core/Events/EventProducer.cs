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

        _queue.Enqueue(normalized);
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
    }
}
