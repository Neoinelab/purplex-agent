using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>받은 선적재 문서: 종류, 본문, 받은 시각(기본 갱신 시각이 된다), 상한을 넘었는지.</summary>
public sealed record RulePreloaded
{
    public required RuleDeployKind Kind { get; init; }

    public required byte[] Body { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public bool OverLimit { get; init; }
}

/// <summary>
/// 한 종류의 선적재 받기: 처음 시도를 넣어 3번까지, 실패하면 5초 뒤에 다시 시도한다(PORTAL-002 BR-38·BR-39).
/// 받기에 성공하면 문서를, 규칙이 없거나 디스크로 진행하기로 했으면 null을 돌려준다. 서비스가 멈추면 취소 예외가 나고 로그를 남기지 않는다(BR-44).
/// </summary>
public sealed class RulePreloadFetch
{
    private const int Attempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly RuleExportAttemptor _attemptor;
    private readonly PortalOptions _options;
    private readonly PortalReplies _replies;

    public RulePreloadFetch(RuleExportAttemptor attemptor, PortalOptions options, PortalReplies replies)
    {
        _attemptor = attemptor;
        _options = options;
        _replies = replies;
    }

    public void Skipped(RuleDeployKind kind) => _replies.Log.Info(PortalRuleLogText.PreloadSkipped(kind));

    public async Task<RulePreloaded?> FetchAsync(RuleDeployKind kind, CancellationToken stop)
    {
        var url = RuleExportAddress.Build(_options.BaseUrl, _options.AgentId, kind);
        _replies.Log.Info(PortalRuleLogText.PreloadStart(kind, url));
        for (var attempt = 1; ; attempt++)
        {
            var result = await _attemptor.AttemptAsync(url, stop).ConfigureAwait(false);
            var verdict = result.Verdict;
            switch (verdict.Next)
            {
                case RuleExportNext.Succeeded:
                    return new RulePreloaded { Kind = kind, Body = result.Body, ReceivedAt = _attemptor.Now, OverLimit = result.OverLimit };
                case RuleExportNext.NoRules:
                    _replies.Log.Info(PortalRuleLogText.PreloadEmpty(kind));
                    return null;
                case RuleExportNext.UseDisk:
                    _replies.Log.Warn(PortalRuleLogText.PreloadGaveUp(kind, verdict.Cause));
                    return null;
            }

            if (attempt >= Attempts)
            {
                _replies.Log.Warn(PortalRuleLogText.PreloadGaveUp(kind, verdict.Cause));
                return null;
            }

            _replies.Log.Warn(PortalRuleLogText.PreloadRetry(kind, verdict.Cause, attempt));
            await _attemptor.WaitAsync(RetryDelay, stop).ConfigureAwait(false);
        }
    }
}
