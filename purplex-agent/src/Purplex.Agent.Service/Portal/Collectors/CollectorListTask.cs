using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Service.Portal.Collectors;

/// <summary>
/// 포털에 실행 중인 Collector 목록을 한 번 묻는다(PORTAL-003 BR-44~BR-53). 목록 갱신(COLL-001 BR-36)이 묻기마다 부른다.
/// 실패해도 서비스 상태에는 영향이 없다. 서비스가 멈추면 요청을 취소하고 로그 없이 취소 예외로 끝난다(BR-53, COLL-001 BR-42).
/// </summary>
public sealed class CollectorListTask : IPortalCollectorSource
{
    private static readonly PortalCollectorAnswer Failure = new(false, []);

    private readonly ICollectorListClient _client;
    private readonly CollectorListRequests _requests;
    private readonly CollectorListReport _report;

    public CollectorListTask(ICollectorListClient client, CollectorListRequests requests, CollectorListReport report)
    {
        _client = client;
        _requests = requests;
        _report = report;
    }

    public async Task<PortalCollectorAnswer> AskAsync(CancellationToken cancellationToken)
    {
        using var timeout = _requests.NewTimeout();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var build = _requests.Build();
            if (build.Request is null)
            {
                _report.Failed(build.Failure!);
                return Failure;
            }

            var response = await _client.GetAsync(build.Request, linked.Token).ConfigureAwait(false);
            return Report(response);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            _report.Failed(CollectorListRequests.TimeoutCause);
            return Failure;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // 어떤 오류든 이 한 번의 묻기가 실패한 것이다. 보호와 연결에는 영향이 없다(BR-52).
            _report.Failed(PortalFailureText.Describe(exception));
            return Failure;
        }
    }

    private PortalCollectorAnswer Report(CollectorListResponse response)
    {
        if (response.StatusCode is < 200 or > 299)
        {
            _report.Failed(PortalFailureText.Handshake(new PortalHandshakeRejectedException(response.StatusCode)));
            return Failure;
        }

        var result = CollectorListReader.Read(response.Body);
        if (result.Failed)
        {
            _report.Failed(result.FailureCause!);
            return Failure;
        }

        _report.Succeeded(result);
        return new PortalCollectorAnswer(true, result.Nodes);
    }
}
