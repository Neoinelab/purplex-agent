using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>보낸 이벤트 기록 대역. 받은 기록을 모은다.</summary>
public sealed class RecordingSentLog : ISentEventLog
{
    private readonly object _gate = new();
    private readonly List<SentEventRecord> _records = [];

    public IReadOnlyList<SentEventRecord> Records
    {
        get { lock (_gate) { return [.. _records]; } }
    }

    public void Add(SentEventRecord record)
    {
        lock (_gate)
        {
            _records.Add(record);
        }
    }
}

/// <summary>
/// 실제 Collector 전송 창구에 메모리 gRPC 호출 가짜와 가짜 시계를 끼운 시험 도구. 노드 주소는 A·B·C(http://10.0.80.11~13:3030)이다.
/// 이벤트는 번호마다 다른 값(LDAP Dn "e번호", RPC ClientName "r번호")을 넣어, 어느 노드가 어느 이벤트를 받았는지 메시지에서 읽는다.
/// </summary>
public sealed class TransportRig : IAsyncDisposable
{
    public const string A = "http://10.0.80.11:3030";
    public const string B = "http://10.0.80.12:3030";
    public const string C = "http://10.0.80.13:3030";
    public const string LdapMethod = "/purplex.collector.v1.LdapEventCollector/IngestEvents";
    public const string RpcMethod = "/purplex.collector.v1.RpcEventCollector/IngestRpcEvents";

    public TransportRig(CollectorTransportSettings? settings = null)
    {
        Links = new MemoryCollectorLinks(Clock);
        Reasons = new StatusReasons(Log);
        Transport = new CollectorEventTransport(
            settings ?? new CollectorTransportSettings { AgentIp = CollectorSamples.AgentIp },
            new CollectorTransportPorts(Links, Clock, Log) { Reasons = Reasons, SentLog = SentLog });
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public MemoryCollectorLinks Links { get; }

    public StatusReasons Reasons { get; }

    public RecordingSentLog SentLog { get; } = new();

    public CollectorEventTransport Transport { get; }

    public static NormalizedEvent Ldap(int number) =>
        CollectorSamples.Normalize(CollectorSamples.LdapEntry("search-blocked") with { Dn = $"e{number}", NativeEventId = number });

    public static NormalizedEvent Rpc(int number) =>
        CollectorSamples.Normalize(CollectorSamples.RpcEntry("call-blocked-tcp") with { ClientName = $"r{number}", NativeEventId = number });

    public static Purplex.Agent.Grpc.LdapEvent AsLdap(byte[] message) => Purplex.Agent.Grpc.LdapEvent.Parser.ParseFrom(message);

    public static Purplex.Agent.Grpc.RpcEvent AsRpc(byte[] message) => Purplex.Agent.Grpc.RpcEvent.Parser.ParseFrom(message);

    public static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    public void Targets(CollectorChannel channel, params string[] addresses) => Transport.UseTargets(channel, addresses);

    public Task<SendResult> SendAsync(NormalizedEvent item) => Transport.SendAsync(item, CancellationToken.None);

    /// <summary>WAL 이벤트로 보낸다.</summary>
    public Task<SendResult> SendStoredAsync(NormalizedEvent item) => Transport.SendStoredAsync(item, CancellationToken.None);

    /// <summary>보내기를 시작하고, 전송 창구가 <paramref name="limit"/> 뒤에 깨어날 타이머를 건 다음 시계를 그만큼 옮긴다.</summary>
    public async Task<SendResult> SendWhileAdvancingAsync(NormalizedEvent item, TimeSpan limit)
    {
        var send = SendAsync(item);
        Assert.True(WaitUntil(() => send.IsCompleted || Clock.HasTimerDueIn(limit)), "시간 제한 타이머가 걸리지 않았습니다");
        Clock.Advance(limit);
        return await send.WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>LDAP 메시지가 도착한 노드 주소를 이벤트 번호(Dn) 순서로.</summary>
    public IReadOnlyList<string> LdapDestinations() =>
        [.. Links.Deliveries.Where(delivery => delivery.Method == LdapMethod).Select(delivery => delivery.Address)];

    public IReadOnlyList<string> RpcDestinations() =>
        [.. Links.Deliveries.Where(delivery => delivery.Method == RpcMethod).Select(delivery => delivery.Address)];

    public int ConnectAttempts(params string[] addresses) => addresses.Sum(address => Links.Node(address).ConnectAttempts);

    public async ValueTask DisposeAsync() => await Transport.DisposeAsync();
}
