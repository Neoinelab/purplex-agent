using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 445 연결 확인 대역(HEALTH-001 BR-9). 계약(Core.Health): <c>ILoopbackPortProbe.CanConnectAsync(int port, TimeSpan timeout, CancellationToken)</c>는
/// 닿으면 true, 거부·시간 초과·소켓 오류면 false를 돌려주고, 소켓 오류가 아닌 예외는 그대로 던진다. Service.Tests·Integration.Tests도 링크해서 쓴다.
/// </summary>
public sealed class FakePortProbe : ILoopbackPortProbe
{
    private readonly object _gate = new();
    private readonly List<(int Port, TimeSpan Timeout)> _requests = [];

    public bool Reachable { get; set; } = true;

    /// <summary>값이 있으면 확인할 때마다 이 예외를 던진다.</summary>
    public Exception? Failure { get; set; }

    public IReadOnlyList<(int Port, TimeSpan Timeout)> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public Task<bool> CanConnectAsync(int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _requests.Add((port, timeout));
        }

        return Failure is { } failure ? throw failure : Task.FromResult(Reachable);
    }
}

/// <summary>수신 버퍼의 가득 참 표시 대역(BR-12). 계약: <c>IQueueFullSource</c>는 지금 표시와 서비스 시작부터 가득 찬 횟수를 준다.</summary>
public sealed class FakeQueueFullSource : IQueueFullSource
{
    public bool QueueFull { get; set; }

    public long FullCount { get; set; }

    /// <summary>가득 찼다가 이미 풀린 일을 하나 더한다.</summary>
    public void FullAndRecovered()
    {
        FullCount++;
        QueueFull = false;
    }
}

/// <summary>WAL 묶음 쓰기 3번 실패 대역(BR-13). 계약: <c>IQueueFailureSource.ReadQueueFailures()</c>가 실패해 잃은 묶음 수와 마지막 원인을 준다.</summary>
public sealed class FakeQueueFailureSource : IQueueFailureSource
{
    public QueueFailureMark Mark { get; set; } = new(0, string.Empty);

    public void Fail(string cause) => Mark = new QueueFailureMark(Mark.Count + 1, cause);

    public QueueFailureMark ReadQueueFailures() => Mark;
}

/// <summary>
/// 상태 파일 대역(BR-28·BR-30). 계약: <c>IAgentStatusFile</c>는 <c>string Path</c>와 <c>void Replace(Stream content)</c>를 가지며 쓰지 못하면 예외를 던진다.
/// 쓴 내용을 차례로 모으고, <see cref="FailNext"/>에 넣은 예외를 차례로 던진다.
/// </summary>
public sealed class RecordingStatusFile : IAgentStatusFile
{
    private readonly object _gate = new();
    private readonly List<byte[]> _written = [];

    public string Path { get; init; } = @"C:\TestData\agent-status.json";

    /// <summary>쓰기마다 하나씩 꺼낸다. null이면 그 쓰기는 성공한다.</summary>
    public Queue<Exception?> FailNext { get; } = new();

    public IReadOnlyList<byte[]> Written
    {
        get
        {
            lock (_gate)
            {
                return [.. _written];
            }
        }
    }

    public void Replace(Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);
        lock (_gate)
        {
            if (FailNext.Count > 0 && FailNext.Dequeue() is { } failure)
            {
                throw failure;
            }

            using var copy = new MemoryStream();
            content.CopyTo(copy);
            _written.Add(copy.ToArray());
        }
    }
}

/// <summary>상태 정보 만들기 대역(BR-6). 앞의 <see cref="FailFirst"/>번은 예외를 던지고, 그 뒤로는 4.2절 running 예에 시각과 사유만 바꿔 돌려준다.</summary>
public sealed class ScriptedHealthComposer : IAgentHealthComposer
{
    private int _calls;

    public int FailFirst { get; set; }

    public AgentHealth Compose(DateTimeOffset timestamp, IReadOnlyList<string> reasons)
    {
        if (++_calls <= FailFirst)
        {
            throw new InvalidOperationException("상태 정보 만들기 실패 흉내");
        }

        var line = HealthStatusLine.From(reasons);
        return HealthSamples.Running with { Timestamp = timestamp, Reasons = reasons, Status = line.Status, Message = line.Message };
    }
}

/// <summary>지표 HTTP 수신 대역(BR-44·BR-45·BR-49). 계약: <c>IMetricsListener.Start(int port)</c>는 열지 못하면 예외를 던진다.</summary>
public sealed class FakeMetricsListener : IMetricsListener
{
    private readonly List<int> _started = [];

    public Exception? Failure { get; set; }

    public IReadOnlyList<int> Started
    {
        get
        {
            lock (_started)
            {
                return [.. _started];
            }
        }
    }

    public void Start(int port)
    {
        lock (_started)
        {
            _started.Add(port);
        }

        if (Failure is { } failure)
        {
            throw failure;
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>포털과 같은 다섯 숫자의 원천 대역(BR-16).</summary>
public sealed class FakePortalCounts : IPortalCountReader
{
    public PortalCounts Value { get; set; } = new(0, 0, 0, 0, 0);

    public PortalCounts Read() => Value;
}

/// <summary>채널별 큐 숫자 대역(BR-23·BR-48). 넣지 않은 채널은 보호가 꺼진 것(null)이다.</summary>
public sealed class FakeHealthQueues : IHealthQueueReader
{
    public Dictionary<EventOrigin, ChannelQueueReading> Channels { get; } = [];

    public ChannelQueueReading? Read(EventOrigin channel) => Channels.TryGetValue(channel, out var reading) ? reading : null;
}

/// <summary>포털 연결 상태 대역(BR-20).</summary>
public sealed class FakePortalLink : IPortalLinkState
{
    public bool Connected { get; set; }
}
