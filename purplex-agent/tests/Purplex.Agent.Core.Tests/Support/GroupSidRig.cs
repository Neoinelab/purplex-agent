using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 실제 Core(기억한 SID, 문서 만들기, 적용 추적기, 다시 조회)와 실제 purplex-rules.dll을 조립한 AGT-002 시험 도구.
/// 대체하는 것은 계정 조회, 공유 메모리 쓰기, 시계다. DLL은 처음부터 연결돼 있다.
/// 계약: <c>GroupSidMemory(ISidResolver, GroupSidMemoryOptions) : ISidResolver</c>, <c>ApplyTrackerOptions.GroupSids</c>,
/// <c>GroupSidRefresher(ApplyTracker, HookDocumentFactory, GroupSidRefreshOptions)</c>와 동기 메서드 <c>RunDue()</c>.
/// </summary>
internal sealed class GroupSidRig : IDisposable
{
    private static readonly DateTimeOffset Modified = new(2026, 11, 4, 0, 0, 0, TimeSpan.Zero);

    private readonly NativeRuleDocumentValidator _native = new(AppContext.BaseDirectory);
    private readonly NativeHookConfigBuilder _builder = new(AppContext.BaseDirectory);

    private readonly DateTimeOffset _start;

    public GroupSidRig(int intervalSeconds = 600)
    {
        _start = Clock.GetUtcNow();
        Resolver = new ScriptedSidResolver(Clock);
        Reasons = new StatusReasons(Log);
        Memory = new GroupSidMemory(Resolver, new GroupSidMemoryOptions { Reasons = Reasons, Log = Log, Clock = Clock });
        Factory = new HookDocumentFactory(
            new RuleNormalizationPipeline(_native, _native, Memory),
            _builder,
            new HookDocumentOptions { Offsets = new ScriptedRules(), ProgramDataDirectory = @"C:\pd" });
        Tracker = new ApplyTracker(
            Effects,
            Log,
            new ApplyTrackerOptions { Reasons = Reasons, Clock = Clock, GroupSids = Memory, NotApplied = Store, Ledger = Ledger });
        Tracker.SetConnected(true);
        Refresher = new GroupSidRefresher(Tracker, Factory, new GroupSidRefreshOptions
        {
            Memory = Memory,
            Clock = Clock,
            Log = Log,
            Interval = TimeSpan.FromSeconds(intervalSeconds),
        });
        // 운영의 주기 처리처럼 시작하자마자 한 번 부른다.
        Refresher.RunDue();
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public ScriptedSidResolver Resolver { get; }

    public StatusReasons Reasons { get; }

    public FakeApplyEffects Effects { get; } = new();

    public FakeNotAppliedStore Store { get; } = new(null);

    /// <summary>상태에 보이는 마지막 규칙 배포 시각의 장부.</summary>
    public PublishedRuleLedger Ledger { get; } = new();

    public GroupSidMemory Memory { get; }

    public HookDocumentFactory Factory { get; }

    public ApplyTracker Tracker { get; }

    public GroupSidRefresher Refresher { get; }

    public int Writes => Effects.Writes.Count;

    public HookDocument LastWritten => Effects.Writes[^1].Document;

    public string? Warning => Reasons.Get(StatusReasonSlot.LdapGroupSid);

    /// <summary>문서를 만들기만 한다(쓰지 않는다). 이름 조회는 일어난다.</summary>
    public HookDocument Build(string rules)
    {
        var outcome = Factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(rules), Modified));
        Assert.Empty(outcome.Errors);
        return outcome.Document!;
    }

    /// <summary>문서를 만들어 쓰고 적용 보고는 기다리게 둔다.</summary>
    public void Publish(string rules, ApplyOrigin origin = ApplyOrigin.OperatorEdit) =>
        Assert.True(Tracker.Publish(Build(rules), origin).Succeeded);

    /// <summary>문서를 쓰고 DLL의 확인까지 받는다.</summary>
    public void Apply(string rules, ApplyOrigin origin = ApplyOrigin.OperatorEdit)
    {
        Publish(rules, origin);
        Confirm();
    }

    public void Confirm() => Report(pending => pending.Document.RulesetHash);

    public void ConfirmWithWrongHash() => Report(_ => "ffffffffffffffff");

    public void Reject()
    {
        var pending = Tracker.Pending!;
        Tracker.HandleReport(LdapEvents.ConfigRejected((long)pending.Sequence, pending.Document.DocumentHash, "bad"));
    }

    /// <summary>시작(0초)에서 <paramref name="second"/>초가 되는 때까지 <see cref="Run"/>한다.</summary>
    public void RunUntil(int second) => Run(second - (int)(Clock.GetUtcNow() - _start).TotalSeconds);

    /// <summary>1초씩 옮기며 운영의 주기 처리(시간 확인, 다시 조회)를 부른다.</summary>
    public void Run(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
            Tracker.CheckTimeout();
            Refresher.RunDue();
        }
    }

    public void Dispose()
    {
        _native.Dispose();
        _builder.Dispose();
    }

    private void Report(Func<PendingDocument, string> rulesetHash)
    {
        var pending = Tracker.Pending!;
        var document = pending.Document;
        Tracker.HandleReport(LdapEvents.ConfigUpdated((long)pending.Sequence, document.DocumentHash, rulesetHash(pending), document.RuleCount));
    }
}
