using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 파일 변경 처리: Windows 대상 규칙이 없으면 지우고, 로그의 규칙 수는 Windows 대상 규칙 수다(RPC-006 BR-16, BR-17).
/// 파일·필터 엔진·감사 정책은 가짜이고, 기대 kind까지 확인하도록 규칙 해석은 실제 purplex-rules.dll을 쓴다.
/// </summary>
public sealed class RuleTargetFileTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly CountingFilterEngine _engine = new();
    private readonly StatusReasons _reasons;

    public RuleTargetFileTests()
    {
        _reasons = new StatusReasons(_log);
    }

    public void Dispose() => _validator.Dispose();

    // Scenario: RPC-006/S-13 정상 파일에 Windows 대상 규칙이 없으면 우리 필터를 지운다
    [Fact]
    [Trait("Scenario", "RPC-006/S-13")]
    public void Change_FileWithOnlyDllRules_RemovesOurFilters()
    {
        // Given
        var installed = PlatformFilterPlanner.Create(RuleFixtures.Bytes("appendix-b/b3.canonical.json"), windowsAcceptsOpnum: true);
        _engine.Install(installed);
        var processor = ProcessorFor("appendix-b/b2-1.json");
        // When
        Process(processor);
        // Then
        Assert.Equal((0, 0), (_engine.Decisions, _engine.Audits));
        Assert.True(_engine.ProviderAndSublayerExist);
        Assert.Contains("Windows 내장 RPC 필터를 모두 지웠습니다 (규칙 없음, 판정 필터 3개, 기록 필터 3개)", _log.Infos);
        Assert.Null(_reasons.Get(StatusReasonSlot.PlatformFilters));
    }

    // Scenario: RPC-006/S-14 L1의 규칙 수는 Windows 대상 규칙 수다
    [Fact]
    [Trait("Scenario", "RPC-006/S-14")]
    public void Change_MixedFile_LogsTheNumberOfWindowsTargetRules()
    {
        // Given
        var processor = ProcessorFor("extra/rpc-target-mixed.json");
        var hash = RuleFixtures.Text("extra/rpc-target-mixed.hash");
        // When
        Process(processor);
        // Then
        Assert.Contains($"Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 3개, 기록 필터 3개, 해시 {hash})", _log.Infos);
    }

    private PlatformFilterChangeProcessor ProcessorFor(string fixture)
    {
        var sids = new TableSidResolver(RuleFixtures.StandardContext().SidTable);
        var pipeline = new RuleNormalizationPipeline(_validator, _validator, sids);
        var file = new FixedRuleFile(new RuleFileContent(RuleFixtures.Bytes(fixture), new DateTimeOffset(2026, 11, 4, 0, 0, 0, TimeSpan.Zero)));
        var applier = new PlatformFilterApplier(_engine, new AuditOn(), new PlatformFilterReporter(_log, _reasons));
        return new PlatformFilterChangeProcessor(new PlatformFilterDocumentLoader(file, pipeline), applier, _clock);
    }

    private void Process(PlatformFilterChangeProcessor processor)
    {
        processor.NotifyChanged();
        _clock.Advance(PlatformFilterChangeProcessor.QuietPeriod);
        processor.Poll();
    }

    private sealed class FixedRuleFile(RuleFileContent content) : IPlatformFilterFile
    {
        public RuleFileContent Read() => content;
    }

    private sealed class AuditOn : IAuditPolicyReader
    {
        public AuditPolicyReading ReadRpcEvents() => new(0, true, true);
    }

    /// <summary>우리 필터의 개수와 공급자·하위 계층의 있고 없음만 기억하는 가짜 엔진.</summary>
    private sealed class CountingFilterEngine : IPlatformFilterEngine
    {
        public int Decisions { get; private set; }

        public int Audits { get; private set; }

        public bool ProviderAndSublayerExist { get; private set; }

        public void Install(PlatformFilterPlan plan)
        {
            (Decisions, Audits) = (plan.Decisions.Count, plan.Audits.Count);
            ProviderAndSublayerExist = true;
        }

        public EngineResult<OpnumProbeResult> ProbeOpnumSupport() => EngineResult<OpnumProbeResult>.Ok(new OpnumProbeResult(true, 0));

        public EngineResult<EngineCounts> Apply(PlatformFilterPlan plan)
        {
            var removed = new EngineCounts(Decisions, Audits);
            Install(plan);
            return EngineResult<EngineCounts>.Ok(removed);
        }

        public EngineResult<EngineCounts> RemoveOwnFilters()
        {
            var removed = new EngineCounts(Decisions, Audits);
            (Decisions, Audits) = (0, 0);
            return EngineResult<EngineCounts>.Ok(removed);
        }

        public EngineResult<EngineRemoval> RemoveAll()
        {
            var removed = RemoveOwnFilters().Value!;
            ProviderAndSublayerExist = false;
            return EngineResult<EngineRemoval>.Ok(new EngineRemoval(removed, true, true));
        }

        public EngineResult<EngineSnapshot> ReadOwn() =>
            EngineResult<EngineSnapshot>.Ok(new EngineSnapshot(ProviderAndSublayerExist, ProviderAndSublayerExist, [], []));
    }
}
