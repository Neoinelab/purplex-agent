using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>핸드셰이크 한 번의 기록. 주소와 헤더, 그리고 가짜 시계로 본 시각.</summary>
public sealed record RecordedHandshake(string Url, string? Authorization, DateTimeOffset At, bool InsecureSkipVerify, byte[]? CaCertificate);

/// <summary>다음 핸드셰이크를 어떻게 처리할지. 계획을 다 쓰면 <see cref="MemoryPortal.Fallback"/>을 쓴다.</summary>
public sealed record PortalPlan
{
    public int RejectStatus { get; init; }

    public bool NeverAnswers { get; init; }

    public Exception? Failure { get; init; }

    public Action<MemoryPortalConnection>? OnAccepted { get; init; }

    /// <summary>값이 있으면 핸드셰이크는 이 작업이 끝난 뒤에야 처리된다(결과가 나오기 전 상태를 보려는 시험용).</summary>
    public Task? Gate { get; init; }

    public static PortalPlan Accept(Action<MemoryPortalConnection>? setup = null) => new() { OnAccepted = setup };

    public static PortalPlan Reject(int statusCode) => new() { RejectStatus = statusCode };

    public static PortalPlan Hang() => new() { NeverAnswers = true };

    public static PortalPlan Throw(Exception exception) => new() { Failure = exception };
}

/// <summary>
/// 메모리 모의 포털(PORTAL-001 BR-64). 네트워크 없이 <see cref="IPortalConnector"/>를 흉내 내어 핸드셰이크와 보낸 메시지를 기록하고,
/// 테스트가 정한 메시지를 에이전트로 넣는다. PORTAL-002·003 시험도 Service.Tests에서 링크해 쓴다.
/// </summary>
public sealed class MemoryPortal : IPortalConnector
{
    private readonly object _gate = new();
    private readonly Queue<PortalPlan> _plans = new();
    private readonly List<RecordedHandshake> _handshakes = [];
    private readonly List<MemoryPortalConnection> _connections = [];
    private readonly TimeProvider _clock;
    private readonly CallOrder? _order;

    public MemoryPortal(TimeProvider clock, CallOrder? order = null)
    {
        _clock = clock;
        _order = order;
    }

    /// <summary>계획이 없을 때의 처리. 기본은 받아들인다.</summary>
    public PortalPlan Fallback { get; set; } = PortalPlan.Accept();

    /// <summary>값이 있고 가짜 시계가 이 시각 전이면 계획과 관계없이 HTTP 503으로 거부한다.</summary>
    public DateTimeOffset? RejectUntil { get; set; }

    public IReadOnlyList<RecordedHandshake> Handshakes
    {
        get
        {
            lock (_gate)
            {
                return [.. _handshakes];
            }
        }
    }

    public IReadOnlyList<MemoryPortalConnection> Connections
    {
        get
        {
            lock (_gate)
            {
                return [.. _connections];
            }
        }
    }

    public int OpenConnectionCount => Connections.Count(connection => !connection.IsDisposed);

    public MemoryPortalConnection? Latest
    {
        get
        {
            var all = Connections;
            return all.Count == 0 ? null : all[^1];
        }
    }

    public void Enqueue(params PortalPlan[] plans)
    {
        lock (_gate)
        {
            foreach (var plan in plans)
            {
                _plans.Enqueue(plan);
            }
        }
    }

    /// <summary>같은 계획을 여러 번 쌓는다.</summary>
    public void Enqueue(int count, PortalPlan plan) => Enqueue([.. Enumerable.Repeat(plan, count)]);

    public async Task<IPortalConnection> ConnectAsync(PortalConnectRequest request, CancellationToken cancellationToken)
    {
        PortalPlan plan;
        lock (_gate)
        {
            _handshakes.Add(new RecordedHandshake(request.Url, request.Authorization, _clock.GetUtcNow(), request.InsecureSkipVerify, request.PrivateCaCertificate));
            plan = _plans.Count > 0 ? _plans.Dequeue() : Fallback;
            if (RejectUntil is { } until && _clock.GetUtcNow() < until)
            {
                plan = PortalPlan.Reject(503);
            }
        }

        _order?.Add("핸드셰이크");
        if (plan.Gate is not null)
        {
            await plan.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (plan.NeverAnswers)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        if (plan.Failure is not null)
        {
            throw plan.Failure;
        }

        if (plan.RejectStatus != 0)
        {
            throw new PortalHandshakeRejectedException(plan.RejectStatus);
        }

        var connection = new MemoryPortalConnection(_clock, _order);
        lock (_gate)
        {
            _connections.Add(connection);
        }

        plan.OnAccepted?.Invoke(connection);
        return connection;
    }
}
