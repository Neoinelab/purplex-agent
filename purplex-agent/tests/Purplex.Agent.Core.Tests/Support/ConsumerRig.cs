using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>전송 창구 대역. 받은 이벤트·message_id·시각을 차례로 기록하고, 결과는 시험이 이벤트마다 정한다(PIPE-001 BR-74).</summary>
public sealed class RecordingTransport : IEventTransport
{
    private readonly object _gate = new();
    private readonly List<(string Name, string MessageId, DateTimeOffset At)> _received = [];
    private readonly TimeProvider _clock;

    public RecordingTransport(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>이벤트와 그 이벤트를 몇 번째 받는지(1부터)로 결과를 정한다. 기본은 늘 보냄.</summary>
    public Func<NormalizedEvent, int, CancellationToken, Task<SendResult>> Behavior { get; init; } = (_, _, _) => Task.FromResult(SendResult.Sent);

    public IReadOnlyList<(string Name, string MessageId, DateTimeOffset At)> Received
    {
        get
        {
            lock (_gate)
            {
                return [.. _received];
            }
        }
    }

    public IReadOnlyList<string> Names => [.. Received.Select(entry => entry.Name)];

    public Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, cancellationToken);

    public Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken)
    {
        var name = WalSamples.NameOf(item);
        int attempt;
        lock (_gate)
        {
            _received.Add((name, item.MessageId, _clock.GetUtcNow()));
            attempt = _received.Count(entry => entry.Name == name);
        }

        return Behavior(item, attempt, cancellationToken);
    }
}

/// <summary>메모리 큐, LDAP·RPC WAL(임시 폴더), 가짜 시계·전송 창구를 실제 consumer에 조립한 시험 도구.</summary>
public sealed class ConsumerRig : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task? _run;

    public ConsumerRig(TempFolder temp, Func<TimeProvider, RecordingTransport>? transport = null, Func<Purplex.Agent.Core.Wal.WalOptions, Purplex.Agent.Core.Wal.WalOptions>? tuneRpc = null)
    {
        Ldap = new WalRig(new WalRigSetup { Folder = temp.PathOf("ldap-queue"), Clock = Clock, Log = Log });
        Rpc = new WalRig(new WalRigSetup { Folder = temp.PathOf("rpc-queue"), Channel = EventOrigin.Rpc, Clock = Clock, Log = Log, Tune = tuneRpc ?? (options => options) });
        Transport = transport?.Invoke(Clock) ?? new RecordingTransport(Clock);
        Sources = new EventConsumerSources(Queue, Ldap.Wal, Rpc.Wal);
        Consumer = new EventConsumer(Sources, Transport, new EventConsumerReporting(Log, Clock));
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public EventMemoryQueue Queue { get; } = new(100_000);

    public WalRig Ldap { get; }

    public WalRig Rpc { get; }

    public RecordingTransport Transport { get; }

    public EventConsumerSources Sources { get; }

    public EventConsumer Consumer { get; }

    public void Enqueue(params NormalizedEvent[] items)
    {
        foreach (var item in items)
        {
            Queue.Enqueue(item);
        }
    }

    /// <summary>consumer를 배경에서 돌린다(쓰기 작업도 함께).</summary>
    public void Start()
    {
        Ldap.StartWriter();
        Rpc.StartWriter();
        _run ??= Task.Run(() => Consumer.RunAsync(_stop.Token));
    }

    public bool WaitForReceived(int count) => WalRig.WaitUntil(() => Transport.Received.Count >= count);

    public async Task StopAsync()
    {
        await _stop.CancelAsync();
        if (_run is not null)
        {
            await _run.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_stop.IsCancellationRequested)
        {
            await _stop.CancelAsync();
        }

        if (_run is not null)
        {
            await Task.WhenAny(_run, Task.Delay(TimeSpan.FromSeconds(10)));
        }

        await Ldap.DisposeAsync();
        await Rpc.DisposeAsync();
        _stop.Dispose();
    }
}
