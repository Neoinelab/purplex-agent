using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

// 조회가 보는 적용·주입 상태를 그 순간의 값으로 모아 Core의 판정에 넘긴다. 프로세스를 열지 않는다(PORTAL-004 BR-25).

/// <summary>LDAP 적용 상태: 적용 추적기(보호 부품이 없는 호스트에서는 null)와 상태 사유.</summary>
public sealed record LdapApplyView(ApplyTracker? Tracker, StatusReasons Reasons);

/// <summary>LDAP 조회의 적용 여부와 미적용 항목. 보호 부품이 조립되지 않은 호스트에는 적용 추적기가 없다.</summary>
public sealed class LdapPullState
{
    private readonly RuleApplyHistoryStore _history;
    private readonly LsassInjectionJournal _journal;
    private readonly ApplyTracker? _tracker;
    private readonly StatusReasons _reasons;

    public LdapPullState(RuleApplyHistoryStore history, LsassInjectionJournal journal, LdapApplyView view)
    {
        _history = history;
        _journal = journal;
        _tracker = view.Tracker;
        _reasons = view.Reasons;
    }

    private LdapApplySnapshot Apply => _tracker?.Snapshot ?? new LdapApplySnapshot();

    public bool RuleUpdated(string rulesetHash) => LdapRuleUpdated.Judge(_history.IsAppliedByDll(rulesetHash), Apply);

    public IReadOnlyList<NotInjectedItem> NotInjected() => LsassNotAppliedItems.Build(_journal.Latest, Apply);

    /// <summary>켜져 있는 LDAP 규칙 적용 실패 사유. 공유 메모리 쓰기 실패처럼 미적용 항목이 없는 실패를 알린다.</summary>
    public string? ApplyFailure() => _reasons.Get(StatusReasonSlot.RulesNotApplied);
}

/// <summary>RPC 주입 쪽의 기록: 마지막 조사와 시도 기록, 그리고 정기 조사를 끈 설정인지.</summary>
public sealed record RpcInjectionRecords(InjectionProbeCache Probes, RpcAttemptLedger Attempts)
{
    public required bool ProbeOff { get; init; }
}

/// <summary>
/// RPC 규칙 통로(현재 문서와 첫 파이프)가 준비되지 않은 것을 처음 안 때를 기억한다(PORTAL-004 BR-37의 1줄).
/// 서비스가 시작할 때는 늘 준비 전이므로 만들어지는 때부터 센다.
/// </summary>
public sealed class RpcChannelGap
{
    private readonly object _gate = new();
    private readonly IRpcInjectionReadiness _readiness;
    private readonly TimeProvider _clock;
    private DateTimeOffset? _since;

    public RpcChannelGap(IRpcInjectionReadiness readiness, TimeProvider clock)
    {
        _readiness = readiness;
        _clock = clock;
        _since = clock.GetUtcNow();
    }

    /// <summary>준비됐으면 null.</summary>
    public DateTimeOffset? Since()
    {
        lock (_gate)
        {
            _since = _readiness.IsReady ? null : _since ?? _clock.GetUtcNow();
            return _since;
        }
    }
}

/// <summary>RPC 프로세스들의 미적용 항목. RPC 보호 부품이 조립된 호스트에만 있다.</summary>
public sealed class RpcNotInjectedReader
{
    private readonly RpcApplyTracker _tracker;
    private readonly RpcInjectionRecords _records;
    private readonly RpcChannelGap _gap;

    public RpcNotInjectedReader(RpcApplyTracker tracker, RpcInjectionRecords records, RpcChannelGap gap)
    {
        _tracker = tracker;
        _records = records;
        _gap = gap;
    }

    public IReadOnlyList<NotInjectedItem> Read() => RpcNotAppliedItems.Build(new RpcNotAppliedFacts
    {
        Apply = _tracker.Snapshot,
        Probe = _records.Probes.Latest,
        ProbeOff = _records.ProbeOff,
        Attempts = _records.Attempts.Snapshot,
        ChannelNotReadySince = _gap.Since(),
    });
}
