namespace Purplex.Agent.Communication.Portal;

/// <summary>본문 스트림을 닫을 때 응답과 클라이언트도 함께 닫는다.</summary>
internal sealed class OwnedStream : Stream
{
    private readonly Stream _inner;
    private readonly IDisposable[] _owners;

    public OwnedStream(Stream inner, params IDisposable[] owners)
    {
        _inner = inner;
        _owners = owners;
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        _inner.ReadAsync(buffer, cancellationToken);

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            foreach (var owner in _owners)
            {
                owner.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
