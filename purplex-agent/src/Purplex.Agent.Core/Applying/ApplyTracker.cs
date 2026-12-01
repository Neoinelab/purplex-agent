using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 쓴 문서가 DLL에 적용됐는지 보고(config_updated/config_rejected)와 시간으로 판단하고, 무엇을 되돌릴지 정한다(BR-65~74).
/// 파일·메모리 쓰기는 <see cref="IApplyEffects"/>에 맡긴다. 여러 스레드(파이프 처리, 시간 확인, 파일 감시)가 부르므로 잠금으로 직렬화한다.
/// </summary>
public sealed class ApplyTracker : IHookDocumentSink, IApplyReportHandler
{
    private readonly object _gate = new();
    private readonly IApplyEffects _effects;
    private readonly IAgentLog _log;
    private readonly ApplyTrackerOptions _options;
    private bool _connected;
    private PendingDocument? _pending;
    private DateTimeOffset? _timerStart;
    private HookDocument? _lastApplied;
    private ulong? _failedSequence;
    private bool _writeFailedSincePending;

    public ApplyTracker(IApplyEffects effects, IAgentLog log, ApplyTrackerOptions options)
    {
        _effects = effects;
        _log = log;
        _options = options;
    }

    public PendingDocument? Pending
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    public HookDocument? LastApplied
    {
        get
        {
            lock (_gate)
            {
                return _lastApplied;
            }
        }
    }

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
            if (!connected)
            {
                _timerStart = null;
            }
            else if (_pending is not null && _timerStart is null)
            {
                _timerStart = Now();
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

    public ApplyOutcome CheckTimeout()
    {
        lock (_gate)
        {
            if (_pending is not { } pending || _timerStart is not { } start || Now() - start < _options.ReportTimeout)
            {
                return new ApplyOutcome(ApplyResult.None);
            }

            var text = ApplyReasonTexts.TimedOut(pending.Sequence, _options.ReportTimeout);
            return Fail(pending, new ApplyFailure(text, ApplyResult.TimedOut, "보고 시간 초과"));
        }
    }

    private DateTimeOffset Now() => _options.Clock.GetUtcNow();

    private SharedRuleWriteResult PublishLocked(HookDocument document, ApplyOrigin origin)
    {
        var written = _effects.WriteDocument(document);
        if (!written.Succeeded)
        {
            ReportWriteFailure(written, origin);
            return written;
        }

        if (written.Warning is not null)
        {
            _log.Warning(written.Warning);
        }

        _options.Ledger?.Record(EventOrigin.Ldap, new PublishedRuleSet(document.RuleCount, document.Version ?? string.Empty, Now()));
        _pending = new PendingDocument(written.Sequence, document, origin);
        _timerStart = _connected ? Now() : null;
        if (origin != ApplyOrigin.Rollback)
        {
            _writeFailedSincePending = false;
            // 새 문서가 대기 중이면 옛 실패 일련번호의 늦은 보고에 되돌림을 다시 쓰지 않는다(BR-73).
            _failedSequence = null;
        }

        return written;
    }

    // 쓰지 못한 문서는 DLL에 가지 않았으니 상태를 fail로 드러낸다. 되돌림 쓰기가 실패해도 앞선 사유는 덮어쓰지 않는다(BR-17, BR-74).
    // 로그는 사유와 별개로 출처에 관계없이 정확히 한 번 남긴다(LDAP-002 BR-67, BR-68).
    private void ReportWriteFailure(SharedRuleWriteResult written, ApplyOrigin origin)
    {
        var detail = written.Error ?? "공유 메모리에 쓰지 못했습니다";
        _log.Warning($"후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: {detail}");
        if (origin == ApplyOrigin.Rollback && _options.Reasons.Get(StatusReasonSlot.RulesNotApplied) is not null)
        {
            return;
        }

        // 이 사유는 실패 뒤에 쓴 문서가 확인될 때만 지운다. 앞서 쓴 대기 문서의 확인은 실패한 문서를 대신하지 못한다(BR-74).
        _writeFailedSincePending = true;
        _options.Reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(detail));
    }

    private ApplyOutcome OnUpdated(LdapEventEntry entry, ulong sequence)
    {
        if (_pending is { } pending && pending.Sequence == sequence)
        {
            return SameValues(pending.Document, entry) ? Confirm(pending) : Mismatch(pending);
        }

        return _failedSequence == sequence ? RewriteAfterLateConfirmation() : new ApplyOutcome(ApplyResult.None);
    }

    private ApplyOutcome OnRejected(LdapEventEntry entry, ulong sequence)
    {
        if (_pending is not { } pending || pending.Sequence != sequence)
        {
            return new ApplyOutcome(ApplyResult.None);
        }

        var text = ApplyReasonTexts.Rejected(sequence, pending.Document.DocumentHash, entry.Reason);
        return Fail(pending, new ApplyFailure(text, ApplyResult.Rejected, $"DLL 거부, 이유: {entry.Reason}"));
    }

    private static bool SameValues(HookDocument document, LdapEventEntry entry) =>
        entry.DocumentHash == document.DocumentHash
        && entry.RulesetHash == document.RulesetHash
        && entry.RuleCount == document.RuleCount;

    private ApplyOutcome Confirm(PendingDocument pending)
    {
        var document = pending.Document;
        _lastApplied = document;
        _pending = null;
        _timerStart = null;
        _effects.RecordApplied(new AppliedRecord(
            pending.Sequence, document.DocumentHash, document.RulesetHash, document.RuleCount, document.Version, document.UpdatedAt, Now()));
        if (pending.Origin != ApplyOrigin.Rollback && !_writeFailedSincePending)
        {
            _options.Reasons.Clear(StatusReasonSlot.RulesNotApplied);
        }

        _log.Information($"규칙 적용을 확인했습니다 (일련번호 {Text(pending.Sequence)}, 해시 {document.DocumentHash})");
        return new ApplyOutcome(ApplyResult.Confirmed);
    }

    // DLL이 이미 그 문서를 적용했으므로 되돌리지 않는다. 두 파서가 어긋났다는 사실을 드러내는 것이 목적이다(BR-68).
    private ApplyOutcome Mismatch(PendingDocument pending)
    {
        _pending = null;
        _timerStart = null;
        _options.Reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.Mismatch(pending.Sequence));
        _log.Error($"적용 보고의 해시가 일치하지 않습니다 (일련번호 {Text(pending.Sequence)}, 해시 {pending.Document.DocumentHash})");
        return new ApplyOutcome(ApplyResult.Mismatch);
    }

    private ApplyOutcome Fail(PendingDocument pending, ApplyFailure failure)
    {
        _pending = null;
        _timerStart = null;
        _log.Warning($"규칙이 적용되지 않았습니다 (일련번호 {Text(pending.Sequence)}, 해시 {pending.Document.DocumentHash}): {failure.Kind}");
        if (pending.Origin == ApplyOrigin.Rollback)
        {
            // 되돌린 문서마저 안 되면 더 되돌리지 않고, 앞선 사유를 그대로 둔다(BR-69).
            if (_options.Reasons.Get(StatusReasonSlot.RulesNotApplied) is null)
            {
                _options.Reasons.Set(StatusReasonSlot.RulesNotApplied, failure.ReasonText);
            }

            return new ApplyOutcome(failure.Result);
        }

        _options.Reasons.Set(StatusReasonSlot.RulesNotApplied, failure.ReasonText);
        _failedSequence = pending.Sequence;
        return new ApplyOutcome(failure.Result) { Notes = RollBack(pending.Origin) };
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

    // 시간 초과로 되돌린 뒤 DLL이 옛 문서를 뒤늦게 적용했을 수 있어, 되돌린 문서를 한 번 더 써서 돌아오게 한다(BR-73).
    private ApplyOutcome RewriteAfterLateConfirmation()
    {
        _failedSequence = null;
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
