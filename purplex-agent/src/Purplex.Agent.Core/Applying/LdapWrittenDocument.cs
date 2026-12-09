using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 지금 공유 메모리에 있는 문서, 규칙 장부의 배포 시각, 다시 보내면 안 되는 문서를 관리한다(AGT-002 BR-8~BR-10).
/// <see cref="ApplyTracker"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class LdapWrittenDocument
{
    private readonly PublishedRuleLedger? _ledger;
    private readonly TimeProvider _clock;
    private readonly HashSet<string> _failedResends = new(StringComparer.Ordinal);
    private bool _resendFailedLast;
    private bool _resendStopped;

    public LdapWrittenDocument(PublishedRuleLedger? ledger, TimeProvider clock)
    {
        _ledger = ledger;
        _clock = clock;
    }

    public HookDocument? Current { get; private set; }

    public void StopResending() => _resendStopped = true;

    public void Written(HookDocument document, ApplyOrigin origin)
    {
        Current = document;
        if (origin is not (ApplyOrigin.Rollback or ApplyOrigin.SidRefresh))
        {
            _failedResends.Clear();
        }

        // 다시 보내기와 그 되돌림은 배포가 아니므로 앞선 배포 시각을 이어 쓴다.
        var keepsTime = origin == ApplyOrigin.SidRefresh || (origin == ApplyOrigin.Rollback && _resendFailedLast);
        var writtenAt = (keepsTime ? _ledger?.Read(EventOrigin.Ldap)?.WrittenAt : null) ?? _clock.GetUtcNow();
        _ledger?.Record(EventOrigin.Ldap, new PublishedRuleSet(document.RuleCount, document.Version ?? string.Empty, writtenAt));
    }

    /// <summary>갱신이 거부, 해시 불일치, 응답 없음으로 끝났다. 되돌림의 실패는 되돌리게 한 갱신을 가리지 않는다.</summary>
    public void Failed(LdapUpdate update)
    {
        if (update.Origin == ApplyOrigin.Rollback)
        {
            return;
        }

        _resendFailedLast = update.Origin == ApplyOrigin.SidRefresh;
        if (_resendFailedLast)
        {
            _failedResends.Add(update.Document.DocumentHash);
        }
    }

    public bool AllowsResend(HookDocument basis, HookDocument rebuilt) =>
        !_resendStopped
        && ReferenceEquals(Current, basis)
        && rebuilt.DocumentHash != basis.DocumentHash
        && !_failedResends.Contains(rebuilt.DocumentHash);
}
