using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>적용 추적기를 Fake 바깥 일과 시계로 조립한 시험 도구. 보고 대기 시간은 10초, DLL은 처음부터 연결돼 있다.</summary>
internal sealed class TrackerRig
{
    public const string RejectionPrefix = "LDAP rules not applied by hook: ";

    public TrackerRig(ulong firstSequence, bool connected = true)
    {
        Effects = new FakeApplyEffects(firstSequence);
        Tracker = new ApplyTracker(
            Effects,
            Log,
            new ApplyTrackerOptions
            {
                Reasons = Reasons,
                Clock = Clock,
                ReportTimeout = TimeSpan.FromSeconds(10),
                Baseline = Baseline,
            });
        Tracker.SetConnected(connected);
    }

    public ManualTimeProvider Clock { get; } = new();

    public FakeApplyEffects Effects { get; }

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public ListAgentLog Log { get; } = new();

    public RuleFileBaseline Baseline { get; } = new();

    public ApplyTracker Tracker { get; }

    public string? Reason => Reasons.Get(StatusReasonSlot.RulesNotApplied);

    public static string RejectedText(ulong sequence, HookDocument document, string reason) =>
        $"{RejectionPrefix}DLL이 거부함 (일련번호 {sequence}, 해시 {document.DocumentHash}): {reason}";

    public static string TimeoutText(ulong sequence) => $"{RejectionPrefix}보고 시간 초과 (일련번호 {sequence}, 10초)";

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
}
