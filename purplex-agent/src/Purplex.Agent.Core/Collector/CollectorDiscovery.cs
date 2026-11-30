namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 목록 갱신 한 번(COLL-001 BR-36·BR-37): 포털에 묻고, 실패하거나 0개면 찾은 목록·LdapCollectorUrls·RpcCollectorUrls 순으로 Collector에게 묻는다.
/// 모두 실패하면 찾은 목록을 그대로 둔다. Collector가 잠깐 재시작하는 동안 대상을 비우지 않으려는 것이다(Q18).
/// </summary>
public sealed class CollectorDiscovery
{
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromMilliseconds(5000);

    private readonly CollectorDiscoverySources _sources;
    private readonly CollectorDiscoveryOptions _options;
    private readonly CollectorDiscoveryRuntime _runtime;

    public CollectorDiscovery(CollectorDiscoverySources sources, CollectorDiscoveryOptions options, CollectorDiscoveryRuntime runtime)
    {
        _sources = sources;
        _options = options;
        _runtime = runtime;
    }

    /// <summary>멈춤 토큰이 취소되면 취소 예외로 끝나고 로그를 남기지 않는다(BR-42).</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var portal = await _sources.Portal.AskAsync(cancellationToken).ConfigureAwait(false);
        if (portal.Succeeded)
        {
            var nodes = CollectorMemberCheck.Usable(portal.Nodes, _runtime.Log);
            if (nodes.Count > 0)
            {
                _runtime.Found.Replace(nodes);
                return;
            }
        }

        foreach (var address in AskOrder())
        {
            if (await TryAddressAsync(address, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private IEnumerable<string> AskOrder()
    {
        var found = _runtime.Found.Nodes.Select(node => CollectorNodeAddress.Of(node, _options.Tls));
        var fallbacks = _options.Fallbacks.Ldap.Concat(_options.Fallbacks.Rpc).Select(CollectorNodeAddress.Canonical);
        return found.Concat(fallbacks).Distinct(StringComparer.Ordinal);
    }

    private async Task<bool> TryAddressAsync(string address, CancellationToken cancellationToken)
    {
        var answer = await AskAsync(address, cancellationToken).ConfigureAwait(false);
        if (answer.Members is null)
        {
            _runtime.Log.Warning(CollectorLogText.MembersFailed(address, answer.Failure ?? CollectorCause.NoMembers));
            return false;
        }

        var usable = CollectorMemberCheck.Usable(answer.Members, _runtime.Log);
        if (usable.Count == 0)
        {
            _runtime.Log.Warning(CollectorLogText.MembersFailed(address, CollectorCause.NoMembers));
            return false;
        }

        _runtime.Log.Information(CollectorLogText.MembersReceived(address, [.. usable.Select(CollectorMemberCheck.Describe)]));
        _runtime.Found.Replace(usable);
        return true;
    }

    private async Task<CollectorMemberAnswer> AskAsync(string address, CancellationToken cancellationToken)
    {
        // 시간 제한 타이머를 묻기 전에 만들어야 가짜 시계를 옮기는 시험과 실제 시계가 같은 순서로 동작한다.
        using var limit = new CancellationTokenSource(AnswerLimit, _runtime.Clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await _sources.Members.AskAsync(address, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CollectorMemberAnswer(null, CollectorCause.MembersTimeout);
        }
    }
}
