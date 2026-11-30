using System.Text;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>받은 Collector 목록 요청 한 번의 기록. 주소와 두 헤더, 가짜 시계로 본 시각.</summary>
public sealed record RecordedCollectorRequest(string Url, string? Authorization, string? Accept, DateTimeOffset At);

/// <summary>다음 요청에 돌려줄 것. 지연은 가짜 시계로 센다. 관문이 있으면 그 작업이 끝난 뒤에야 처리한다.</summary>
public sealed record CollectorPlan
{
    public int StatusCode { get; init; } = 200;

    public byte[] Body { get; init; } = [];

    public TimeSpan Delay { get; init; }

    public Task? Gate { get; init; }

    public Exception? Failure { get; init; }

    public static CollectorPlan Ok(string body) => new() { Body = new UTF8Encoding(false).GetBytes(body) };

    public static CollectorPlan Status(int statusCode) => new() { StatusCode = statusCode, Body = [] };
}

/// <summary>
/// 메모리 REST 모의 포털(PORTAL-003 BR-55). 네트워크 없이 Collector 목록 요청을 받아 주소와 헤더를 기록하고 정한 응답을 돌려준다.
/// 따로 정하지 않으면 실행 중인 노드 하나를 곧바로 돌려준다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class MemoryCollectorPortal : ICollectorListClient
{
    private readonly object _gate = new();
    private readonly List<RecordedCollectorRequest> _requests = [];
    private readonly TimeProvider _clock;

    public MemoryCollectorPortal(TimeProvider clock)
    {
        _clock = clock;
    }

    public CollectorPlan Plan { get; set; } =
        CollectorPlan.Ok("""[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"RUNNING"}]""");

    public IReadOnlyList<RecordedCollectorRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public async Task<CollectorListResponse> GetAsync(CollectorListRequest request, CancellationToken cancellationToken)
    {
        CollectorPlan plan;
        lock (_gate)
        {
            _requests.Add(new RecordedCollectorRequest(request.Url, request.Authorization, request.Accept, _clock.GetUtcNow()));
            plan = Plan;
        }

        if (plan.Gate is not null)
        {
            await plan.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (plan.Delay > TimeSpan.Zero)
        {
            await Task.Delay(plan.Delay, _clock, cancellationToken).ConfigureAwait(false);
        }

        return plan.Failure is not null ? throw plan.Failure : new CollectorListResponse(plan.StatusCode, plan.Body);
    }
}
