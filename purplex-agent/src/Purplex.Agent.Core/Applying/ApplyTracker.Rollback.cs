namespace Purplex.Agent.Core.Applying;

/// <summary>실패한 갱신의 되돌리기(LDAP-001 BR-69~BR-74, PORTAL-004 BR-8). <see cref="ApplyTracker"/>의 잠금 안에서만 부른다.</summary>
public sealed partial class ApplyTracker
{
    // 되돌린 문서마저 안 되면 더 되돌리지 않는다(BR-69).
    private ApplyOutcome Fail(LdapUpdate update, ApplyResult result)
    {
        _update = null;
        _written.Failed(update);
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

        if (origin is ApplyOrigin.PortalDeploy or ApplyOrigin.OperatorEdit or ApplyOrigin.SidRefresh)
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
}
