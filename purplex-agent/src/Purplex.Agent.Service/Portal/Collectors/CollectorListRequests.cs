using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Service.Portal.Collectors;

/// <summary>목록 요청을 만들었거나, CA 파일을 읽지 못해 요청을 접어야 하는 원인이다.</summary>
public sealed record CollectorRequestBuild(CollectorListRequest? Request, string? Failure);

/// <summary>Collector 목록 요청(PORTAL-003 BR-44~BR-46)과 5,000ms 제한을 만든다. 제한은 시계를 따른다.</summary>
public sealed class CollectorListRequests
{
    public const string TimeoutCause = "시간 초과 (5000ms)";

    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(5000);

    private readonly PortalOptions _options;
    private readonly PortalRestSecurity _security;
    private readonly TimeProvider _clock;

    public CollectorListRequests(PortalOptions options, PortalRestSecurity security, TimeProvider clock)
    {
        _options = options;
        _security = security;
        _clock = clock;
    }

    public CollectorRequestBuild Build()
    {
        var security = _security.Read();
        if (security.Failure is not null)
        {
            return new CollectorRequestBuild(null, security.Failure);
        }

        var request = new CollectorListRequest
        {
            Url = CollectorListUrl.From(_options.BaseUrl),
            Authorization = security.Authorization,
            InsecureSkipVerify = security.InsecureSkipVerify,
            PrivateCaCertificate = security.PrivateCa,
        };
        return new CollectorRequestBuild(request, null);
    }

    /// <summary>제한 시간이 지나면 취소되는 원천. 요청을 보내기 전에 만들어 가짜 시계가 곧바로 움직여도 제한이 그 시각부터 세어진다.</summary>
    public CancellationTokenSource NewTimeout() => new(Limit, _clock);
}
