using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// RPC 이벤트 경로를 Fake 시계·로그 위에 조립한 시험 도구. 계약(Core.Events): <c>RpcIntakeLimits(int ReceiveCapacity, int ManagementCapacity)</c>,
/// <c>RpcEventIntake(RpcEventLineReader, RpcIntakeLimits, RpcLogGate)</c>(<c>IRpcConnectionSource</c>), <c>RpcEventStages { AgentId, Throttle, Reports, HashWatch, Status, Counters, Log, CounterLog }</c>,
/// <c>RpcEventProducer(RpcEventIntake, RpcEventStages, EventMemoryQueue)</c>, <c>RpcRuntimeStatus(RpcApplyTracker, RuntimeCounters, TimeProvider)</c>.
/// </summary>
internal sealed class RpcFlow
{
    public RpcFlow(EventMemoryQueue queue, int receiveCapacity = 100, int maxPerSecond = 0)
    {
        Queue = queue;
        Intake = new RpcEventIntake(new RpcEventLineReader(Log), new RpcIntakeLimits(receiveCapacity, 1024), new RpcLogGate(Clock, Log));
        HashWatch = new RulesetHashWatch(Clock, Log, "RPC 이벤트");
        Tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = Reasons, Log = Log, HashWatch = HashWatch });
        Throttle = new EventThrottle(maxPerSecond, Clock);
        Producer = new RpcEventProducer(
            Intake,
            new RpcEventStages
            {
                AgentId = "dc01",
                Throttle = Throttle,
                Reports = Tracker,
                HashWatch = HashWatch,
                Status = new RpcRuntimeStatus(Tracker, Counters, Clock),
                Counters = Counters,
                Log = Log,
                CounterLog = Log,
            },
            queue);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public RuntimeCounters Counters { get; } = new();

    public RpcEventIntake Intake { get; }

    public RulesetHashWatch HashWatch { get; }

    public RpcApplyTracker Tracker { get; }

    public EventThrottle Throttle { get; }

    public EventMemoryQueue Queue { get; }

    public RpcEventProducer Producer { get; }

    /// <summary>줄을 연결 PID와 함께 받기만 한다(처리는 하지 않음).</summary>
    public void Feed(byte[] line, uint connectionProcessId = RpcEvents.DefaultProcessId) =>
        Intake.OpenConnection(connectionProcessId).Accept(line);

    /// <summary>줄을 받아 처리 단계까지 돌린다.</summary>
    public void Receive(byte[] line, uint connectionProcessId = RpcEvents.DefaultProcessId)
    {
        Feed(line, connectionProcessId);
        Producer.ProcessAvailable();
    }

    public async Task<FakeEventTransport> DeliverAsync(int expected)
    {
        var transport = new FakeEventTransport();
        using var stop = new CancellationTokenSource();
        var run = new EventConsumer(Queue, transport, new EventConsumerReporting(Log, TimeProvider.System)).RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => transport.Received.Count >= expected, TimeSpan.FromSeconds(10)));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        return transport;
    }
}

/// <summary>LDAP 이벤트 경로(기존 코드)를 같은 메모리 큐에 연결해 조립한 시험 도구. RPC 경로와 나란히 돌려 서로 영향이 없는지 본다.</summary>
internal sealed class LdapFlow
{
    public LdapFlow(EventMemoryQueue queue, ManualTimeProvider clock, int maxPerSecond = 0)
        : this(queue, clock, (new IgnoredReports(), maxPerSecond))
    {
    }

    public LdapFlow(EventMemoryQueue queue, ManualTimeProvider clock, IApplyReportHandler reports)
        : this(queue, clock, (reports, 0))
    {
    }

    private LdapFlow(EventMemoryQueue queue, ManualTimeProvider clock, (IApplyReportHandler Reports, int MaxPerSecond) setup)
    {
        var reports = setup.Reports;
        Throttle = new EventThrottle(setup.MaxPerSecond, clock);
        Recent = new RecentList();
        var intake = new EventIntake(new LdapEventLineReader(Log), new ReceiveBuffer(100), new ManagementBuffer(1024, Log));
        Producer = new EventProducer(
            intake,
            new EventStages
            {
                AgentId = "dc01",
                Throttle = Throttle,
                Reports = reports,
                HashWatch = new RulesetHashWatch(clock, Log),
                Status = new FixedStatus(),
                RecentEvents = Recent,
                Counters = Counters,
            },
            queue);
    }

    public ListAgentLog Log { get; } = new();

    public EventThrottle Throttle { get; }

    public RuntimeCounters Counters { get; } = new();

    public RecentList Recent { get; }

    public EventProducer Producer { get; }

    public void Receive(byte[] line)
    {
        Producer.Accept(line);
        Producer.ProcessAvailable();
    }

    public sealed class RecentList : IRecentEventSink
    {
        public List<NormalizedEvent> Items { get; } = [];

        public void Append(NormalizedEvent item) => Items.Add(item);
    }

    private sealed class IgnoredReports : IApplyReportHandler
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);
    }

    private sealed class FixedStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(0, 0, 0, 0);
    }
}
