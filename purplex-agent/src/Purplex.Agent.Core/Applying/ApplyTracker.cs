using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 쓴 문서가 DLL에 적용됐는지 보고(config_updated/config_rejected)와 시간으로 판단하고, 다시 쓸지 되돌릴지 정한다.
/// 파일·메모리 쓰기는 <see cref="IApplyEffects"/>에 맡긴다. 여러 스레드(파이프 처리, 시간 확인, 파일 감시)가 부르므로 잠금으로 직렬화한다.
/// </summary>
public sealed class ApplyTracker : IHookDocumentSink, IApplyReportHandler
{
    private readonly object _gate = new();
    private readonly IApplyEffects _effects;
    private readonly IAgentLog _log;
    private readonly LdapDocumentWriter _writer;
    private readonly ApplyTrackerOptions _options;
    private readonly ApplyReasonBoard _board;
    private readonly LdapFailureMemory _failures;

    // 거부·응답 없음으로 끝난 갱신이 쓴 일련번호. 늦은 확인을 알아보는 데 쓴다(PORTAL-004 BR-8).
    private readonly HashSet<ulong> _failedSequences = [];
    private bool _connected;
    private LdapUpdate? _update;
    private HookDocument? _lastApplied;

    public ApplyTracker(IApplyEffects effects, IAgentLog log, ApplyTrackerOptions options)
    {
        _effects = effects;
        _log = log;
        _writer = new LdapDocumentWriter(effects, log);
        _options = options;
        _board = new ApplyReasonBoard(options.Reasons);
        _failures = new LdapFailureMemory(options.NotApplied);
    }

    public PendingDocument? Pending => Locked(() => _update?.Pending);

    public HookDocument? LastApplied => Locked(() => _lastApplied);

    public LdapApplySnapshot Snapshot => Locked(() => new LdapApplySnapshot
    {
        Connected = _connected,
        InProgress = _update is { } update
            ? new LdapUpdateProgress(update.Writes, update.LastSequence, update.StartedAt) { IsRollback = update.Origin == ApplyOrigin.Rollback }
            : null,
        LastFailure = _failures.Latest,
    });

    public SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin)
    {
        lock (_gate)
        {
            return PublishLocked(document, origin);
        }
    }

    public void SetConnected(bool connected)
    {
        lock (_gate)
        {
            _connected = connected;
            if (connected)
            {
                _update?.Connected(Now());
            }
            else
            {
                _update?.Disconnected();
            }
        }
    }

    public ApplyOutcome HandleReport(LdapEventEntry entry)
    {
        lock (_gate)
        {
            var sequence = (ulong)Math.Max(entry.ConfigSequence, 0);
            return entry.Operation switch
            {
                "config_updated" => OnUpdated(entry, sequence),
                "config_rejected" => OnRejected(entry, sequence),
                _ => new ApplyOutcome(ApplyResult.None),
            };
        }
    }

    /// <summary>기다림이 끝났으면 다시 쓴다. 3번 다시 쓴 뒤에도 보고가 없을 때만 <see cref="ApplyResult.TimedOut"/>(응답 없음)이다.</summary>
    public ApplyOutcome CheckTimeout()
    {
        lock (_gate)
        {
            if (_update is not { } update || !update.IsDue(Now(), _options.ReportTimeout))
            {
                return new ApplyOutcome(ApplyResult.None);
            }

            if (!update.CanRewrite)
            {
                return GiveUp(update);
            }

            var number = update.CountRewrite(Now());
            if (number == 1)
            {
                _board.FirstRewrite(update.Origin);
            }

            _writer.WriteAgain(update, number);
            return new ApplyOutcome(ApplyResult.None);
        }
    }

    private T Locked<T>(Func<T> read)
    {
        lock (_gate)
        {
            return read();
        }
    }

    private DateTimeOffset Now() => _options.Clock.GetUtcNow();

    private SharedRuleWriteResult PublishLocked(HookDocument document, ApplyOrigin origin)
    {
        var written = _writer.Write(document);
        if (!written.Succeeded)
        {
            _board.WriteFailed(LdapDocumentWriter.FailureDetail(written), origin);
            return written;
        }

        _options.Ledger?.Record(EventOrigin.Ldap, new PublishedRuleSet(document.RuleCount, document.Version ?? string.Empty, Now()));
        _update = new LdapUpdate(new PendingDocument(written.Sequence, document, origin), Now());
        if (_connected)
        {
            _update.Connected(Now());
        }

        if (origin != ApplyOrigin.Rollback)
        {
            // 새 문서가 대기 중이면 옛 실패 일련번호의 늦은 보고에 되돌림을 다시 쓰지 않는다.
            _failedSequences.Clear();
        }

        _board.NewDocumentWritten(origin);
        return written;
    }

    private ApplyOutcome OnUpdated(LdapEventEntry entry, ulong sequence)
    {
        if (_update is { } update && update.Includes(sequence))
        {
            return SameValues(update.Document, entry) ? Confirm(update, sequence) : Mismatch(update, sequence);
        }

        return _failedSequences.Contains(sequence) ? RewriteAfterLateConfirmation() : new ApplyOutcome(ApplyResult.None);
    }

    private ApplyOutcome OnRejected(LdapEventEntry entry, ulong sequence)
    {
        if (_update is not { } update || !update.Includes(sequence) || entry.DocumentHash != update.Document.DocumentHash)
        {
            return new ApplyOutcome(ApplyResult.None);
        }

        LogNotApplied(update, sequence, $"DLL 거부, 이유: {entry.Reason}");
        _board.Rejected(ApplyReasonTexts.Rejected(sequence, update.Document.DocumentHash, entry.Reason), update.Origin);
        _failures.Failed(Stamp(update).Rejected(entry), update.Origin);
        return Fail(update, ApplyResult.Rejected);
    }

    private ApplyOutcome GiveUp(LdapUpdate update)
    {
        LogNotApplied(update, update.LastSequence, $"응답 없음 (같은 규칙을 {update.Writes}번 씀)");
        _board.NoResponse(update.Origin);
        _failures.Failed(Stamp(update).NoResponse(), update.Origin);
        return Fail(update, ApplyResult.TimedOut) with { Waited = _options.ReportTimeout * (LdapUpdate.MaxRewrites + 1) };
    }

    private LdapFailureStamp Stamp(LdapUpdate update) => new(update, _options.Journal?.Latest.ProcessId, Now());

    private void LogNotApplied(LdapUpdate update, ulong sequence, string kind) =>
        _log.Warning($"규칙이 적용되지 않았습니다 (일련번호 {Text(sequence)}, 해시 {update.Document.DocumentHash}): {kind}");

    private static bool SameValues(HookDocument document, LdapEventEntry entry) =>
        entry.DocumentHash == document.DocumentHash
        && entry.RulesetHash == document.RulesetHash
        && entry.RuleCount == document.RuleCount;

    private ApplyOutcome Confirm(LdapUpdate update, ulong sequence)
    {
        var document = update.Document;
        _lastApplied = document;
        _update = null;
        _effects.RecordApplied(new AppliedRecord(
            sequence, document.DocumentHash, document.RulesetHash, document.RuleCount, document.Version, document.UpdatedAt, Now()));
        _board.Confirmed(update.Origin);
        _failures.Confirmed(update.Origin);
        _log.Information($"규칙 적용을 확인했습니다 (일련번호 {Text(sequence)}, 해시 {document.DocumentHash})");
        return new ApplyOutcome(ApplyResult.Confirmed);
    }

    // DLL이 이미 그 문서를 적용했으므로 되돌리지 않는다. 두 파서가 어긋났다는 사실을 드러내는 것이 목적이다(BR-68).
    private ApplyOutcome Mismatch(LdapUpdate update, ulong sequence)
    {
        _update = null;
        _board.Mismatched(sequence);
        _failures.Mismatched(Stamp(update).Mismatch(sequence), update.Origin);
        _log.Error($"적용 보고의 해시가 일치하지 않습니다 (일련번호 {Text(sequence)}, 해시 {update.Document.DocumentHash})");
        return new ApplyOutcome(ApplyResult.Mismatch);
    }

    // 되돌린 문서마저 안 되면 더 되돌리지 않는다(BR-69).
    private ApplyOutcome Fail(LdapUpdate update, ApplyResult result)
    {
        _update = null;
        var outcome = new ApplyOutcome(result) { Writes = update.Writes };
        if (update.Origin == ApplyOrigin.Rollback)
        {
            return outcome;
        }

        _failedSequences.UnionWith(update.Sequences);
        return outcome with { Notes = RollBack(update.Origin) };
    }

    private List<string> RollBack(ApplyOrigin origin)
    {
        var notes = new List<string>();
        if (origin == ApplyOrigin.PortalDeploy)
        {
            RestoreFile(notes);
        }

        if (origin is ApplyOrigin.PortalDeploy or ApplyOrigin.OperatorEdit)
        {
            RestoreMemory(notes);
        }

        return notes;
    }

    private void RestoreFile(List<string> notes)
    {
        var restored = _effects.RestoreRulesFile();
        if (restored.Restored)
        {
            _options.Baseline.Update(restored.Bytes);
        }
        else
        {
            notes.Add(ApplyOutcome.FileNotRestored);
        }
    }

    private void RestoreMemory(List<string> notes)
    {
        if (_lastApplied is null || !PublishLocked(_lastApplied, ApplyOrigin.Rollback).Succeeded)
        {
            notes.Add(ApplyOutcome.MemoryNotRestored);
        }
    }

    // 응답 없음으로 되돌린 뒤 DLL이 옛 문서를 뒤늦게 적용했을 수 있어, 되돌린 문서를 한 번 더 써서 돌아오게 한다(BR-8).
    private ApplyOutcome RewriteAfterLateConfirmation()
    {
        _failedSequences.Clear();
        if (_lastApplied is null)
        {
            return new ApplyOutcome(ApplyResult.None);
        }

        var written = PublishLocked(_lastApplied, ApplyOrigin.Rollback);
        var notes = written.Succeeded ? [] : new List<string> { ApplyOutcome.MemoryNotRestored };
        return new ApplyOutcome(ApplyResult.LateConfirmationRewritten) { Notes = notes };
    }

    private static string Text(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
