using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

internal enum WalReadKind
{
    Event,
    Lost,
    Skipped,
    End,
}

/// <summary>읽기 결과 하나. Lost의 Cause가 null이면 L507 없이 잃은 수만 센다(깨진 구간 안에 통째로 든 이벤트, BR-20).</summary>
internal sealed record WalReadStep(WalReadKind Kind)
{
    public NormalizedEvent? Event { get; init; }

    /// <summary>Event면 마지막 레코드 뒤, Skipped면 건너뛴 구간의 시작.</summary>
    public long Offset { get; init; }

    public long Count { get; init; }

    public string? Cause { get; init; }

    public static WalReadStep EndOfData { get; } = new(WalReadKind.End);
}

/// <summary>
/// 세그먼트 하나의 레코드를 이벤트로 합친다(PIPE-001 BR-21~BR-24). 일련번호가 같은 조각을 0번부터 차례로 이어 붙이고,
/// 끊기면 그 이벤트만 잃음으로 알린 뒤 다음 레코드부터 계속 읽는다. 로그와 수 세기는 부르는 쪽이 한다.
/// </summary>
internal sealed class WalEventReader : IDisposable
{
    internal const string MissingPiece = "조각이 모자람";
    internal const string TornEvent = "쓰는 중에 멈춘 이벤트";

    private readonly WalRecordCursor _cursor;
    private readonly EventOrigin _channel;
    private readonly Queue<WalReadStep> _ready = new();
    private readonly List<byte[]> _pieces = [];
    private WalRecordHead? _pending;
    private long _pendingStart;
    private long? _lastSerial;
    private long? _droppedSerial;
    private bool _afterSkip;

    public WalEventReader(WalRecordCursor cursor, EventOrigin channel)
    {
        _cursor = cursor;
        _channel = channel;
    }

    /// <summary>모두 처리한 곳. 합치는 중인 이벤트가 있으면 그 시작이다.</summary>
    public long SafeOffset => _pending is null ? _cursor.Offset : _pendingStart;

    public long MaxSerial { get; private set; }

    /// <summary>파일을 더 읽지 않고 꺼낼 결과가 남았는지.</summary>
    public bool HasReady => _ready.Count > 0;

    /// <summary>final이면 끝에서 모자란 이벤트를 쓰다 멈춘 것으로 보고 잃는다. 아니면 더 쓰일 때까지 기다린다.</summary>
    public WalReadStep Next(long limit, bool final)
    {
        while (_ready.Count == 0)
        {
            var step = _cursor.Next(limit, final);
            switch (step.Kind)
            {
                case WalRecordKind.Record:
                    Accept(step);
                    break;
                case WalRecordKind.Skipped:
                    _afterSkip = true;
                    _ready.Enqueue(new WalReadStep(WalReadKind.Skipped) { Offset = step.Start, Count = step.Length });
                    break;
                case WalRecordKind.Torn:
                    DropPending();
                    _ready.Enqueue(new WalReadStep(WalReadKind.Lost) { Count = 1, Cause = TornEvent });
                    break;
                default:
                    if (final && _pending is not null)
                    {
                        DropPending();
                        _ready.Enqueue(new WalReadStep(WalReadKind.Lost) { Count = 1, Cause = TornEvent });
                        break;
                    }

                    return WalReadStep.EndOfData;
            }
        }

        return _ready.Dequeue();
    }

    public void Dispose() => _cursor.Dispose();

    private void Accept(WalRecordStep record)
    {
        var head = record.Head;
        MaxSerial = Math.Max(MaxSerial, head.Serial);
        if (_pending is { } pending)
        {
            if (head.Serial == pending.Serial && head.Index == pending.Index + 1)
            {
                Continue(head, record);
                return;
            }

            _droppedSerial = pending.Serial;
            DropPending();
            _ready.Enqueue(new WalReadStep(WalReadKind.Lost) { Count = 1, Cause = MissingPiece });
        }

        // 깨진 구간 안에 통째로 든 이벤트는 일련번호가 건너뛴 만큼으로만 알 수 있다.
        var hidden = _afterSkip && _lastSerial is { } last ? Math.Max(0, head.Serial - last - 1) : 0;
        _afterSkip = false;
        _lastSerial = head.Serial;
        if (head.Index != 0)
        {
            if (head.Serial != _droppedSerial)
            {
                _droppedSerial = head.Serial;
                _ready.Enqueue(new WalReadStep(WalReadKind.Lost) { Count = hidden + 1, Cause = MissingPiece });
            }

            return;
        }

        if (hidden > 0)
        {
            _ready.Enqueue(new WalReadStep(WalReadKind.Lost) { Count = hidden });
        }

        _pendingStart = record.Start;
        Continue(head, record);
    }

    private void Continue(WalRecordHead head, WalRecordStep record)
    {
        _pending = head;
        _pieces.Add(record.Piece!);
        if (head.Index + 1 < head.Count)
        {
            return;
        }

        var document = _pieces.SelectMany(piece => piece).ToArray();
        DropPending();
        var read = WalDocument.Read(document, _channel);
        _ready.Enqueue(read.Event is { } item
            ? new WalReadStep(WalReadKind.Event) { Event = item, Offset = record.End }
            : new WalReadStep(WalReadKind.Lost) { Count = 1, Cause = read.Failure });
    }

    private void DropPending()
    {
        _pending = null;
        _pieces.Clear();
    }
}
