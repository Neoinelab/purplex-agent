using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// RPC 규칙 문서 경로를 조립한 시험 도구. 계약(Core): <c>RpcDocumentFactory(RuleNormalizationPipeline)</c>,
/// <c>RpcApplyTrackerOptions { Reasons, Log, HashWatch }</c>, <c>RpcApplyTracker(options)</c>,
/// <c>RpcRuleApplier(RpcDocumentFactory, ISharedRuleWriter, RpcApplyTracker)</c>, <c>RpcStartupSelector(IStartupRuleFiles, RpcDocumentFactory, StatusReasons)</c>.
/// </summary>
internal sealed class RpcRig : IDisposable
{
    private readonly NativeRuleDocumentValidator? _native;

    private RpcRig(NativeRuleDocumentValidator? native, RuleNormalizationPipeline pipeline, ulong windowSequence)
    {
        _native = native;
        Window = windowSequence == 0 ? new FakeSharedRuleWindow() : FakeSharedRuleWindow.WithSequence(windowSequence);
        Factory = new RpcDocumentFactory(pipeline);
        HashWatch = new RulesetHashWatch(Clock, Log, "RPC 이벤트");
        Tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = Reasons, Log = Log, HashWatch = HashWatch });
    }

    public static DateTimeOffset FixtureUpdatedAt { get; } = RuleFixtures.StandardContext().DefaultUpdatedAt;

    public FakeSharedRuleWindow Window { get; }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public RulesetHashWatch HashWatch { get; }

    public RpcDocumentFactory Factory { get; }

    public RpcApplyTracker Tracker { get; }

    public string? NotAppliedReason => Reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    public string? FileInvalidReason => Reasons.Get(StatusReasonSlot.RpcRulesFileInvalid);

    /// <summary>실제 purplex-rules.dll로 검증·정규화하고, SID는 normalize-context.tsv 표로 바꾼다.</summary>
    public static RpcRig WithNativeRules(ulong windowSequence = 0)
    {
        var native = new NativeRuleDocumentValidator(AppContext.BaseDirectory, rejectBannedRules: false);
        var sids = new TableSidResolver(RuleFixtures.StandardContext().SidTable);
        return new RpcRig(native, new RuleNormalizationPipeline(native, native, sids), windowSequence);
    }

    /// <summary>문서 글자로 결과를 정하는 Fake 규칙 해석기로 조립한다. 정규화 결과는 <c>CANON[글자]@수정시각초</c>다.</summary>
    public static RpcRig WithScriptedRules(ScriptedRules rules, ulong windowSequence = 0) =>
        new(null, new RuleNormalizationPipeline(rules, rules, rules), windowSequence);

    public RpcRuleApplier ApplierOver(ISharedRuleWriter writer) => new(Factory, writer, Tracker);

    public RpcRuleApplier Applier(SharedRuleSlotSettings? slot = null) =>
        ApplierOver(new SharedRuleDocumentWriter(Window, Window, slot ?? new SharedRuleSlotSettings(1, 8192)));

    public static byte[] Bytes(string pathBelowRules) => RuleFixtures.Bytes(pathBelowRules);

    public static RuleFileContent File(string pathBelowRules) => new(RuleFixtures.Bytes(pathBelowRules), FixtureUpdatedAt);

    public ulong SlotDocumentHash(int slot) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(Window.Slice(SharedRuleLayout.SlotInfoOffset(slot) + 16, 8));

    public void Dispose() => _native?.Dispose();
}
