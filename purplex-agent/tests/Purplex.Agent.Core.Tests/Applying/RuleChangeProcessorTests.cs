using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

public sealed class RuleChangeProcessorTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly RuleFileBaseline _baseline = new();

    public void Dispose() => _folder.Dispose();

    private sealed class FileReader : IRuleFileReader
    {
        private readonly string _path;

        public FileReader(string path)
        {
            _path = path;
        }

        public int Reads { get; private set; }

        public bool Unreadable { get; set; }

        public RuleFileContent Read()
        {
            Reads++;
            if (Unreadable)
            {
                throw new IOException("읽기 실패 흉내");
            }

            return new RuleFileContent(File.ReadAllBytes(_path), File.GetLastWriteTimeUtc(_path));
        }
    }

    private sealed class RecordingApplier : IRuleApplier
    {
        public List<(RuleFileContent File, ApplyOrigin Origin)> Calls { get; } = [];

        public RulePublishOutcome Result { get; set; } = new(true, []);

        public RulePublishOutcome Apply(RuleFileContent file, ApplyOrigin origin)
        {
            Calls.Add((file, origin));
            return Result;
        }
    }

    private (RuleChangeProcessor Processor, FileReader Reader, RecordingApplier Applier, string Path) Build(string content)
    {
        var path = _folder.Write("ldap-rules.json", content);
        var reader = new FileReader(path);
        var applier = new RecordingApplier();
        var options = new RuleChangeOptions { Clock = _clock, Baseline = _baseline, Reasons = _reasons, Log = _log };
        return (new RuleChangeProcessor(reader, applier, options), reader, applier, path);
    }

    // Scenario: LDAP-001/S-41 깨진 파일이 고쳐지면 사유가 사라진다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-41")]
    public void Poll_FixedFile_ClearsInvalidFileReasonAndAppliesAsOperatorEdit()
    {
        var (processor, _, applier, _) = Build("GOOD-fixed");
        _reasons.Set(StatusReasonSlot.RulesFileInvalid, "LDAP rules file invalid: 빈 규칙으로 시작했습니다");

        processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        processor.Poll();

        Assert.DoesNotContain(_reasons.Current, reason => reason.StartsWith("LDAP rules file invalid:", StringComparison.Ordinal));
        var call = Assert.Single(applier.Calls);
        Assert.Equal(ApplyOrigin.OperatorEdit, call.Origin);
    }

    // Scenario: LDAP-001/S-42 알림을 모아 처리하고 같은 내용은 건너뛴다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-42")]
    [InlineData("B", 3, 100, 500, 1, 1)]
    [InlineData("B", 1, 0, 499, 0, 0)]
    [InlineData("A", 1, 0, 500, 1, 0)]
    public void Poll_CoalescesNotificationsAndSkipsSameContent(string content, int notifications, int gapMs, int waitMs, int reads, int writes)
    {
        var (processor, reader, applier, _) = Build(content);
        _baseline.Update("A"u8.ToArray());

        for (var index = 0; index < notifications; index++)
        {
            processor.NotifyChanged();
            if (index < notifications - 1)
            {
                _clock.Advance(TimeSpan.FromMilliseconds(gapMs));
                processor.Poll();
            }
        }

        _clock.Advance(TimeSpan.FromMilliseconds(waitMs));
        processor.Poll();

        Assert.Equal(reads, reader.Reads);
        Assert.Equal(writes, applier.Calls.Count);
    }

    // Scenario: LDAP-001/S-43 검증에 실패한 편집은 이전 규칙을 유지한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-43")]
    public void Poll_EditFailingValidation_WritesNothingAndLogsEveryError()
    {
        var (processor, _, applier, path) = Build("INVALID-edit");
        applier.Result = new RulePublishOutcome(false, ["rules[0]: 오류 하나", "rules[1]: 오류 둘"]);

        processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        processor.Poll();

        Assert.Contains(_log.Warnings, line => line.Contains("오류 하나", StringComparison.Ordinal));
        Assert.Contains(_log.Warnings, line => line.Contains("오류 둘", StringComparison.Ordinal));
        Assert.Equal("INVALID-edit", File.ReadAllText(path));
    }

    private sealed class UnusedSink : IHookDocumentSink
    {
        public int Published { get; private set; }

        public Purplex.Agent.Core.SharedMemory.SharedRuleWriteResult Publish(Purplex.Agent.Core.Hook.HookDocument document, ApplyOrigin origin)
        {
            Published++;
            return new Purplex.Agent.Core.SharedMemory.SharedRuleWriteResult(true, 1, null);
        }
    }

    // Scenario: LDAP-001/S-43 검증에 실패한 편집은 이전 규칙을 유지한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-43")]
    public void Poll_EditFailingValidationWhileOffsetsUnavailable_StillLogsEveryRuleError()
    {
        var path = _folder.Write("ldap-rules.json", "INVALID-edit");
        var rules = new ScriptedRules { OffsetsAvailable = false };
        var pipeline = new RuleNormalizationPipeline(rules, rules, rules);
        var options = new Purplex.Agent.Core.Hook.HookDocumentOptions { Offsets = rules, ProgramDataDirectory = @"C:\pd" };
        var sink = new UnusedSink();
        var applier = new RuleApplier(new Purplex.Agent.Core.Hook.HookDocumentFactory(pipeline, rules, options), sink);
        var processor = new RuleChangeProcessor(
            new FileReader(path),
            applier,
            new RuleChangeOptions { Clock = _clock, Baseline = _baseline, Reasons = _reasons, Log = _log });

        processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        processor.Poll();

        Assert.Equal(0, sink.Published);
        Assert.Contains(_log.Warnings, line => line.Contains("오류 하나", StringComparison.Ordinal));
        Assert.Contains(_log.Warnings, line => line.Contains("오류 둘", StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-44 실행 중 파일이 사라져도 이전 규칙을 유지한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-44")]
    [InlineData("deleted")]
    [InlineData("unreadable")]
    public void Poll_FileGoneOrUnreadable_KeepsPreviousRulesWithOneWarning(string event_)
    {
        var (processor, reader, applier, path) = Build("GOOD");
        if (event_ == "deleted")
        {
            File.Delete(path);
        }
        else
        {
            reader.Unreadable = true;
        }

        processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        processor.Poll();

        Assert.Empty(applier.Calls);
        Assert.Single(_log.Warnings);
    }

    // Scenario: LDAP-001/S-56 되돌린 파일은 운영자 편집으로 다시 처리하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-56")]
    public void Poll_FileRestoredByRollback_IsNotReprocessedAsOperatorEdit()
    {
        var (processor, _, applier, path) = Build("EDITED");
        var rig = new TrackerRig(firstSequence: 7);
        var tracker = new ApplyTracker(
            rig.Effects,
            _log,
            new ApplyTrackerOptions { Reasons = _reasons, Clock = _clock, ReportTimeout = TimeSpan.FromSeconds(10), Baseline = _baseline });
        tracker.SetConnected(true);
        var first = tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);
        tracker.HandleReport(LdapEvents.ConfigUpdated((long)first.Sequence, Documents.A.DocumentHash, Documents.A.RulesetHash, Documents.A.RuleCount));
        var second = tracker.Publish(Documents.B, ApplyOrigin.PortalDeploy);
        tracker.HandleReport(LdapEvents.ConfigRejected((long)second.Sequence, Documents.B.DocumentHash, "bad"));
        File.WriteAllBytes(path, rig.Effects.BackupBytes!);
        var pendingBefore = tracker.Pending;

        processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        processor.Poll();

        Assert.Empty(applier.Calls);
        Assert.Equal(pendingBefore, tracker.Pending);
    }
}
