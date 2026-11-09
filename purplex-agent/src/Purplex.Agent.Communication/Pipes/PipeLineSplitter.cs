using System.Buffers;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 바이트 모드 파이프에서 읽은 조각을 이어 붙여 <c>\n</c> 기준 줄로 나눈다(BR-48, 49).
/// 줄바꿈을 포함해 4,194,304바이트를 넘는 줄은 다음 줄바꿈까지 버리고 실패 수를 1 늘린다.
/// </summary>
public sealed class PipeLineSplitter
{
    private const int MaxLineBytes = 4194304;

    private readonly ArrayBufferWriter<byte> _pending = new();
    private long _failedCount;
    private bool _discarding;

    public long FailedCount => Interlocked.Read(ref _failedCount);

    public IReadOnlyList<byte[]> Feed(ReadOnlySpan<byte> chunk)
    {
        var lines = new List<byte[]>();
        while (!chunk.IsEmpty)
        {
            var newline = chunk.IndexOf((byte)'\n');
            var part = newline < 0 ? chunk : chunk[..newline];
            Consume(part, newline >= 0, lines);
            chunk = newline < 0 ? [] : chunk[(newline + 1)..];
        }

        return lines;
    }

    /// <summary>연결이 끊기면 줄바꿈이 없는 남은 조각을 버린다(BR-48). 실패로 세지 않는다.</summary>
    public void Disconnected()
    {
        _pending.ResetWrittenCount();
        _discarding = false;
    }

    private void Consume(ReadOnlySpan<byte> part, bool endsLine, List<byte[]> lines)
    {
        if (_discarding)
        {
            _discarding = !endsLine;
            return;
        }

        // 줄바꿈 한 바이트까지 합쳐 상한을 넘는지 본다.
        if (_pending.WrittenCount + part.Length >= MaxLineBytes)
        {
            Interlocked.Increment(ref _failedCount);
            _pending.ResetWrittenCount();
            _discarding = !endsLine;
            return;
        }

        _pending.Write(part);
        if (!endsLine)
        {
            return;
        }

        if (_pending.WrittenCount > 0)
        {
            lines.Add(_pending.WrittenSpan.ToArray());
        }

        _pending.ResetWrittenCount();
    }
}
