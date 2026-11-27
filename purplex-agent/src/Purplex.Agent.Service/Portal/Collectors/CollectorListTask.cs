using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Service.Portal.Collectors;

/// <summary>
/// 서비스를 시작할 때 포털에 실행 중인 Collector 목록을 배경에서 한 번 묻는다(PORTAL-003 BR-51). WebSocket 연결과 register를 기다리지 않고,
/// 실패해도 다시 묻지 않으며 서비스 상태에는 영향이 없다. 서비스가 멈추면 요청을 취소하고 로그를 남기지 않는다(BR-53).
/// </summary>
public sealed class CollectorListTask
{
    private readonly ICollectorListClient _client;
    private readonly CollectorListRequests _requests;
    private readonly CollectorListReport _report;

    public CollectorListTask(ICollectorListClient client, CollectorListRequests requests, CollectorListReport report)
    {
        _client = client;
        _requests = requests;
        _report = report;
    }

    public async Task RunAsync(CancellationToken stop)
    {
        using var timeout = _requests.NewTimeout();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timeout.Token);
        try
        {
            var build = _requests.Build();
            if (build.Request is null)
            {
                _report.Failed(build.Failure!);
                return;
            }

            var response = await _client.GetAsync(build.Request, linked.Token).ConfigureAwait(false);
            Report(response);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 로그를 남기지 않는다.
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            _report.Failed(CollectorListRequests.TimeoutCause);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // 어떤 오류든 이 한 번의 묻기가 실패한 것이다. 보호와 연결에는 영향이 없다(BR-52).
            _report.Failed(PortalFailureText.Describe(exception));
        }
    }

    private void Report(CollectorListResponse response)
    {
        if (response.StatusCode is < 200 or > 299)
        {
            _report.Failed(PortalFailureText.Handshake(new PortalHandshakeRejectedException(response.StatusCode)));
            return;
        }

        var result = CollectorListReader.Read(response.Body);
        if (result.Failed)
        {
            _report.Failed(result.FailureCause!);
            return;
        }

        _report.Succeeded(result);
    }
}
