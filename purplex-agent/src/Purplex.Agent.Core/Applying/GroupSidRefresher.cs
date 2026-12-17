using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 주기와 재시도 시각에 그룹 SID를 다시 조회하고, 문서가 달라지면 <see cref="ApplyTracker"/>에 다시 보내게 한다(AGT-002 BR-5~BR-16).
/// 계정 조회는 오래 걸릴 수 있으므로 <see cref="RunDue"/>는 다른 주기 처리를 막지 않는 곳에서 부른다.
/// </summary>
public sealed class GroupSidRefresher
{
    private readonly ApplyTracker _tracker;
    private readonly HookDocumentFactory _factory;
    private readonly GroupSidRefreshOptions _options;
    private DateTimeOffset _nextPeriodic;
    private int _running;

    public GroupSidRefresher(ApplyTracker tracker, HookDocumentFactory factory, GroupSidRefreshOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _tracker = tracker;
        _factory = factory;
        _options = options;
        _nextPeriodic = options.Clock.GetUtcNow() + options.Interval;
    }

    /// <summary>
    /// 서비스가 멈추기 시작할 때 부른다. 돌아온 뒤에 끝난 조회는 다시 보내지 않는다(BR-22). 진행 중인 조회는 기다리지 않는다.
    /// </summary>
    public void Stop()
    {
        _options.UserSids?.Stop();
        _tracker.StopResending();
    }

    /// <summary>때가 된 조회를 한다. 앞의 호출이 끝나지 않았으면 바로 돌아온다(BR-13).</summary>
    public void RunDue()
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            return;
        }

        try
        {
            RunTurn();
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    private void RunTurn()
    {
        if (_options.UserSids?.Due() is { } retry)
        {
            var result = _factory.CreateWith(retry.File, _options.Memory);
            _options.UserSids.RetryCompleted(retry, result,
                document => PublishRetry(retry, document));
            return;
        }

        var now = _options.Clock.GetUtcNow();
        var periodic = now >= _nextPeriodic;
        var names = new HashSet<string>(_options.Memory.DueRetries(), StringComparer.OrdinalIgnoreCase);
        if (!periodic && names.Count == 0)
        {
            return;
        }

        // 조회 전에 잡아 둬야 조회하는 동안 바뀐 문서를 알아본다(BR-12).
        var basis = _tracker.Current;
        if (periodic)
        {
            _nextPeriodic = now + _options.Interval;
            names.UnionWith(basis?.Groups?.Sids.Keys ?? []);
        }

        foreach (var name in names)
        {
            var kind = basis?.Groups?.Users.Contains(name) == true ? RuleLookupKind.UserName : RuleLookupKind.AccountName;
            _options.Memory.Resolve(new RuleLookup(kind, name));
        }

        if (basis?.Groups is { Sids.Count: > 0 } use)
        {
            Rebuild(basis, use);
        }
    }

    private RulePublishOutcome PublishRetry(UserSidRetry retry, HookDocument document)
    {
        if (_options.UserSidPublisher is { } publisher)
        {
            return publisher.Publish(retry.File, document);
        }
        else
        {
            var sent = _tracker.Publish(document, ApplyOrigin.SidRefresh);
            return new RulePublishOutcome(sent.Succeeded, sent.Succeeded ? [] : [sent.Error ?? "공유 메모리에 쓰지 못했습니다"]);
        }
    }

    private void Rebuild(HookDocument basis, GroupSidUse use)
    {
        var rebuilt = _factory.CreateWith(use.Source, _options.Memory.Remembered);
        if (rebuilt.Document is null)
        {
            _options.UserSids?.RejectRefresh(use.Source, rebuilt);
            _options.Log.Warning("LDAP 문서를 다시 만들지 못해 지금 규칙을 유지합니다");
            return;
        }

        _tracker.Resend(basis, rebuilt.Document);
    }
}
