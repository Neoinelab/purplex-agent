using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>포털 Collector 목록 묻기 대역. 정한 답을 돌려주고 물은 수를 센다.</summary>
public sealed class FakePortalCollectorSource : IPortalCollectorSource
{
    private int _asked;

    public PortalCollectorAnswer Answer { get; set; } = new(false, []);

    public int Asked => Volatile.Read(ref _asked);

    public Task<PortalCollectorAnswer> AskAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _asked);
        return Task.FromResult(Answer);
    }
}

/// <summary>
/// Collector에게 목록 묻기(GetClusterMembers) 대역. 주소마다 답을 정한다. 정하지 않은 주소와 <see cref="Hang"/>으로 정한 주소는
/// 취소될 때까지 답하지 않는다(응답 시간 초과는 부르는 쪽이 가짜 시계로 잰다).
/// </summary>
public sealed class FakeCollectorMemberSource : ICollectorMemberSource
{
    private readonly object _gate = new();
    private readonly Dictionary<string, CollectorMemberAnswer?> _answers = [];
    private readonly List<string> _asked = [];

    public IReadOnlyList<string> Asked
    {
        get { lock (_gate) { return [.. _asked]; } }
    }

    public void Answer(string address, params ClusterMemberEntry[] members)
    {
        lock (_gate)
        {
            _answers[address] = new CollectorMemberAnswer(members, null);
        }
    }

    public void Fail(string address, string cause)
    {
        lock (_gate)
        {
            _answers[address] = new CollectorMemberAnswer(null, cause);
        }
    }

    public void Hang(string address)
    {
        lock (_gate)
        {
            _answers[address] = null;
        }
    }

    public async Task<CollectorMemberAnswer> AskAsync(string address, CancellationToken cancellationToken)
    {
        CollectorMemberAnswer? answer;
        lock (_gate)
        {
            _asked.Add(address);
            _answers.TryGetValue(address, out answer);
        }

        if (answer is not null)
        {
            return answer;
        }

        await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        throw new InvalidOperationException("도달하지 않음");
    }
}

/// <summary>전송 대상이 바뀔 때마다 받은 값을 시각과 함께 기록한다.</summary>
public sealed class RecordingTargetSink : ICollectorTargetSink
{
    private readonly object _gate = new();
    private readonly List<(CollectorChannel Channel, IReadOnlyList<string> Targets)> _calls = [];

    public IReadOnlyList<(CollectorChannel Channel, IReadOnlyList<string> Targets)> Calls
    {
        get { lock (_gate) { return [.. _calls]; } }
    }

    public void UseTargets(CollectorChannel channel, IReadOnlyList<string> addresses)
    {
        lock (_gate)
        {
            _calls.Add((channel, [.. addresses]));
        }
    }
}

/// <summary>정해 둔 결과를 차례로 돌려주는 전송 창구 대역. 결과가 바닥나면 보냄이다. 예외를 정하면 늘 그 예외를 던진다.</summary>
public sealed class ScriptedEventTransport : IEventTransport
{
    private readonly Queue<SendResult> _results;
    private int _calls;

    public ScriptedEventTransport(params SendResult[] results)
    {
        _results = new Queue<SendResult>(results);
    }

    public Func<CancellationToken, Exception>? Failure { get; init; }

    public int Calls => Volatile.Read(ref _calls);

    public Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, cancellationToken);

    public Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        if (Failure is not null)
        {
            throw Failure(cancellationToken);
        }

        lock (_results)
        {
            return Task.FromResult(_results.Count > 0 ? _results.Dequeue() : SendResult.Sent);
        }
    }
}
