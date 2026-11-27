using System.Text;
using System.Threading.Channels;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>에이전트가 보낸 Close 프레임.</summary>
public sealed record RecordedClose(int Code, string Description);

/// <summary>
/// 메모리 모의 포털의 연결 하나. 에이전트가 보낸 메시지를 순서대로 기록하고, 테스트가 정한 프레임을 받기에 넣는다.
/// 보내기를 끝내지 않거나 실패시키는 규칙은 보낸 글자를 보고 정한다.
/// </summary>
public sealed class MemoryPortalConnection : IPortalConnection
{
    private readonly object _gate = new();
    private readonly List<string> _sent = [];
    private readonly Channel<PortalFragment> _inbox = Channel.CreateUnbounded<PortalFragment>();
    private readonly TimeProvider _clock;
    private readonly CallOrder? _order;
    private int _inFlight;
    private int _disposed;

    public MemoryPortalConnection(TimeProvider clock, CallOrder? order)
    {
        _clock = clock;
        _order = order;
    }

    public IReadOnlyList<string> Sent
    {
        get
        {
            lock (_gate)
            {
                return [.. _sent];
            }
        }
    }

    public List<DateTimeOffset> SentAt { get; } = [];

    /// <summary>이 규칙이 참인 글자의 보내기는 끝나지 않는다(취소될 때까지).</summary>
    public Func<string, bool> HangSend { get; set; } = _ => false;

    /// <summary>이 규칙이 예외를 돌려주는 글자의 보내기는 그 예외로 실패한다.</summary>
    public Func<string, Exception?> FailSend { get; set; } = _ => null;

    public bool HangClose { get; set; }

    /// <summary>참이면 보내기를 프레임 여러 개로 나눠 받는 것처럼 느리게 한다. 겹친 보내기를 잡으려는 것이다.</summary>
    public bool SplitSends { get; set; }

    public bool Overlapped { get; private set; }

    public RecordedClose? ClosedByAgent { get; private set; }

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public IEnumerable<string> MessageTypes() => Sent.Select(TypeOf);

    public static string TypeOf(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return document.RootElement.GetProperty("messageType").GetString()!;
    }

    public void Inject(string text) => Inject(Encoding.UTF8.GetBytes(text), isText: true);

    public void Inject(byte[] data, bool isText) =>
        _inbox.Writer.TryWrite(new PortalFragment(isText ? PortalFragmentKind.Text : PortalFragmentKind.Binary, data, true, 0));

    /// <summary>메시지 하나를 조각 여러 개로 넣는다. 마지막 조각에만 끝 표시가 붙는다.</summary>
    public void InjectFragments(params byte[][] fragments)
    {
        for (var index = 0; index < fragments.Length; index++)
        {
            var last = index == fragments.Length - 1;
            _inbox.Writer.TryWrite(new PortalFragment(PortalFragmentKind.Text, fragments[index], last, 0));
        }
    }

    public void InjectClose(int code) =>
        _inbox.Writer.TryWrite(new PortalFragment(PortalFragmentKind.Close, [], true, code));

    public async Task SendTextAsync(string text, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _inFlight) > 1)
        {
            Overlapped = true;
        }

        try
        {
            if (SplitSends)
            {
                for (var frame = 0; frame < 3; frame++)
                {
                    await Task.Delay(10, cancellationToken).ConfigureAwait(false);
                }
            }

            if (HangSend(text))
            {
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            }

            if (FailSend(text) is { } failure)
            {
                throw failure;
            }

            Record(text);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    public async Task<PortalFragment> ReceiveAsync(CancellationToken cancellationToken) =>
        await _inbox.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);

    public async Task CloseAsync(int code, string description, CancellationToken cancellationToken)
    {
        if (HangClose)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        ClosedByAgent = new RecordedClose(code, description);
        _order?.Add("포털 Close 받음");
    }

    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _disposed, 1);
        _inbox.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }

    private void Record(string text)
    {
        lock (_gate)
        {
            _sent.Add(text);
            SentAt.Add(_clock.GetUtcNow());
        }

        _order?.Add("포털 받음: " + TypeOf(text));
    }
}
