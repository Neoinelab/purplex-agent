using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Portal.Rules;

namespace Purplex.Agent.Service.Hosting;

/// <summary>이번 시작에서 고른 규칙. 준비 중간에 끼는 단계(기준 바이트)가 어떤 규칙으로 시작했는지 알아야 해서 시작 경로가 넘겨 준다.</summary>
public sealed class StartupHandoff
{
    private readonly RuleTurns _turns;
    private StartupRuleSelection? _selection;

    public StartupHandoff(RuleTurns turns)
    {
        _turns = turns;
    }

    public StartupRuleSelection? Selection
    {
        get => Volatile.Read(ref _selection);
        set => Volatile.Write(ref _selection, value);
    }

    /// <summary>첫 문서를 쓴 일을 알린다. 시작 때 적용이 끝났으므로 기다리던 포털 배포가 차례를 얻는다(PORTAL-002 BR-23).</summary>
    public void FirstDocumentWritten() => _turns.Ldap.StartupDone();
}

/// <summary>
/// 첫 문서를 쓴 바로 뒤에 기준 바이트를 정한다(BR-25, 시작 경로 6단계). 파일을 다시 읽지 않고 고른 규칙의 바이트를 쓴다.
/// Core의 준비 단계가 문서 쓰기와 파이프 시작을 한 번에 돌려서, 그 사이 단계는 이렇게 포트를 감싸서 끼운다.
/// </summary>
public sealed class BaselineRecordingSink : IHookDocumentSink
{
    private readonly IHookDocumentSink _inner;
    private readonly RuleFileBaseline _baseline;
    private readonly StartupHandoff _handoff;

    public BaselineRecordingSink(IHookDocumentSink inner, RuleFileBaseline baseline, StartupHandoff handoff)
    {
        _inner = inner;
        _baseline = baseline;
        _handoff = handoff;
    }

    public SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin)
    {
        var result = _inner.Publish(document, origin);
        if (_handoff.Selection is { } selection)
        {
            _baseline.RecordStartup(selection, result.Succeeded);
        }

        _handoff.FirstDocumentWritten();
        return result;
    }
}

/// <summary>파이프 시작 직후 주기 처리를 시작하고 공용 consumer를 한 번만 시작한다(시작 경로 7단계). 파이프가 실패해도 규칙 파일 처리와 시간 확인은 살아 있어야 해서 결과와 상관없이 시작한다.</summary>
public sealed class WorkStartingPipe : IPipeStarter
{
    private readonly IPipeStarter _inner;
    private readonly IBackgroundWork _work;
    private readonly ISharedConsumer _consumer;

    public WorkStartingPipe(IPipeStarter inner, IBackgroundWork work, ISharedConsumer consumer)
    {
        _inner = inner;
        _work = work;
        _consumer = consumer;
    }

    public async Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        var created = await _inner.StartAsync(cancellationToken).ConfigureAwait(false);
        _work.Start();
        _consumer.StartOnce();
        return created;
    }

    public Task StopAsync() => _inner.StopAsync();
}
