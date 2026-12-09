using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 적용 추적기를 Fake 바깥 일과 시계로 조립한 시험 도구. 보고 대기 시간은 10초, DLL은 처음부터 연결돼 있다.
/// 계약(PORTAL-004): <c>ApplyTrackerOptions.NotApplied</c>(<c>INotAppliedStore?</c>), 경고 자리 <c>StatusReasonSlot.RulesApplyWarning</c>.
/// </summary>
internal sealed class TrackerRig
{
    public const string RejectionPrefix = "LDAP rules not applied by hook: ";
    public const string Waiting = "LDAP rule config not updated: waiting";
    public const string NoResponse = "LDAP rule config not updated: no_response";

    public TrackerRig(ulong firstSequence, bool connected = true, NotAppliedRecord? stored = null)
    {
        Effects = new FakeApplyEffects(firstSequence);
        Store = new FakeNotAppliedStore(stored);
        Tracker = new ApplyTracker(
            Effects,
            Log,
            new ApplyTrackerOptions
            {
                Reasons = Reasons,
                Clock = Clock,
                ReportTimeout = TimeSpan.FromSeconds(10),
                Baseline = Baseline,
                Ledger = Ledger,
                NotApplied = Store,
            });
        Tracker.SetConnected(connected);
    }

    public ManualTimeProvider Clock { get; } = new();

    public FakeApplyEffects Effects { get; }

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public ListAgentLog Log { get; } = new();

    public RuleFileBaseline Baseline { get; } = new();

    public ApplyTracker Tracker { get; }

    public FakeNotAppliedStore Store { get; }

    public PublishedRuleLedger Ledger { get; } = new();

    public string? Reason => Reasons.Get(StatusReasonSlot.RulesNotApplied);

    public string? Warning => Reasons.Get(StatusReasonSlot.RulesApplyWarning);

    /// <summary>
    /// 마지막 적용 문서가 A(일련번호 7)이고 <paramref name="source"/> 출처의 문서B를 8로 쓴 상태를 만든다.
    /// 이어지는 다시 쓰기는 9·10·11, 되돌림은 12다(PORTAL-004 시나리오의 번호).
    /// </summary>
    public static TrackerRig WithPendingB(ApplyOrigin source = ApplyOrigin.PortalDeploy)
    {
        var rig = new TrackerRig(firstSequence: 7);
        rig.PublishAndConfirm(Documents.A);
        rig.Tracker.Publish(Documents.B, source);
        return rig;
    }

    /// <summary>운영의 주기 처리처럼 1초씩 옮기며 확인한다. 결과가 정해진 처리만 돌려준다.</summary>
    public IReadOnlyList<ApplyOutcome> Run(int seconds)
    {
        var decided = new List<ApplyOutcome>();
        for (var second = 0; second < seconds; second++)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
            var outcome = Tracker.CheckTimeout();
            if (outcome.Result != ApplyResult.None)
            {
                decided.Add(outcome);
            }
        }

        return decided;
    }

    /// <summary>공유 메모리에 성공한 쓰기를 "문서 이름+일련번호"로 적는다. 앞의 <paramref name="skip"/>건은 뺀다.</summary>
    public string Written(int skip) => string.Join(' ', Effects.Writes.Skip(skip).Select(write => $"{NameOf(write.Document)}{write.Sequence}"));

    public static string RejectedText(ulong sequence, HookDocument document, string reason) =>
        $"{RejectionPrefix}DLL이 거부함 (일련번호 {sequence}, 해시 {document.DocumentHash}): {reason}";

    public ApplyOutcome Confirm(HookDocument document, ulong sequence) =>
        Tracker.HandleReport(LdapEvents.ConfigUpdated((long)sequence, document.DocumentHash, document.RulesetHash, document.RuleCount));

    public ApplyOutcome Reject(HookDocument document, ulong sequence, string reason = "bad") =>
        Tracker.HandleReport(LdapEvents.ConfigRejected((long)sequence, document.DocumentHash, reason));

    /// <summary>문서를 쓰고 같은 값의 보고로 확인까지 마쳐 "마지막 적용 문서"로 만든다.</summary>
    public void PublishAndConfirm(HookDocument document)
    {
        var written = Tracker.Publish(document, ApplyOrigin.OperatorEdit);
        Confirm(document, written.Sequence);
    }

    private static string NameOf(HookDocument document) =>
        document == Documents.A ? "A" : document == Documents.B ? "B" : document == Documents.C ? "C" : "?";
}
