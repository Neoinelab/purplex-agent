using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Infrastructure.Wal;

/// <summary>
/// 세그먼트 하나에 덧붙이는 쓰기. 쓰기 손잡이는 내려 쓰기가 끝나면 닫는다.
/// 쓰기 손잡이가 열려 있으면 다른 쪽이 FileShare.Read로 열지 못해, 쓰는 중인 세그먼트를 읽는 쪽(시험·진단)이 실패하기 때문이다.
/// </summary>
internal sealed class WalSegmentFileWriter : IWalFileWriter
{
    private readonly string _path;
    private FileStream? _stream;
    private long _length;

    public WalSegmentFileWriter(string path)
    {
        _path = path;
        _length = new FileInfo(path).Length;
    }

    public long Length => _length;

    public void Append(ReadOnlySpan<byte> bytes)
    {
        var stream = _stream ??= OpenForWrite();
        stream.Seek(_length, SeekOrigin.Begin);
        stream.Write(bytes);
        _length += bytes.Length;
    }

    public void Flush()
    {
        if (_stream is null)
        {
            return;
        }

        try
        {
            _stream.Flush(flushToDisk: true);
        }
        finally
        {
            Close();
        }
    }

    public void SetLength(long length)
    {
        Close();
        using (var stream = OpenForWrite())
        {
            stream.SetLength(length);
            stream.Flush(flushToDisk: true);
        }

        _length = length;
    }

    public void Dispose() => Close();

    private FileStream OpenForWrite() =>
        new(_path, FileMode.Open, FileAccess.Write, FileShare.Read | FileShare.Delete);

    private void Close()
    {
        var stream = _stream;
        _stream = null;
        try
        {
            stream?.Dispose();
        }
        catch (IOException)
        {
            // 내려 쓰기에 실패한 손잡이는 닫을 때도 같은 오류를 낼 수 있다. 원래 오류와 되돌리기(SetLength)를 가리지 않게 무시한다.
        }
    }
}
