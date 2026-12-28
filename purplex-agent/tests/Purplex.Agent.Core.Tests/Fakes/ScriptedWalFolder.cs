using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 실제 WAL 폴더 구현을 감싸 실패와 지연을 흉내 내는 대역(PIPE-001 BR-74). 파일은 실제 임시 폴더에 쓴다.
/// 내려 쓰기 실패·지연, 세그먼트 열기 실패·지연을 시험이 정한다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class ScriptedWalFolder : IWalFolder
{
    private readonly IWalFolder _inner;
    private readonly object _gate = new();
    private readonly List<DateTimeOffset> _flushTimes = [];
    private int _failedFlushes;
    private int _failReads;

    public ScriptedWalFolder(IWalFolder inner, TimeProvider clock)
    {
        _inner = inner;
        Clock = clock;
    }

    public TimeProvider Clock { get; }

    /// <summary>처음 이만큼의 내려 쓰기가 IOException("디스크 오류")을 던진다. -1이면 늘 던진다.</summary>
    public int FailFlushes { get; set; }

    /// <summary>내려 쓰기 한 번이 가짜 시계로 이만큼 걸린다.</summary>
    public TimeSpan FlushDelay { get; set; }

    /// <summary>값이 있으면 실패하는 내려 쓰기가 IOException 대신 이 예외를 던진다(HEALTH-001 큐 실패 원인).</summary>
    public Exception? FlushError { get; set; }

    /// <summary>켜져 있으면 내려 쓰기가 <see cref="ReleaseFlush"/>까지 멈춘다.</summary>
    public bool HoldFlush { get; set; }

    /// <summary>세그먼트 파일을 읽으려고 열 때 던질 예외.</summary>
    public Exception? OpenReadFailure { get; set; }

    /// <summary>정하면 <see cref="OpenReadFailure"/>·<see cref="OpenReadDelay"/>가 이 이름의 세그먼트 파일에만 걸린다.</summary>
    public string? ScriptedFile { get; set; }

    /// <summary>세그먼트 파일의 다음 이만큼의 읽기(열기 또는 스트림 읽기)가 IOException("읽기 오류")을 던진다. 그 뒤는 정상이다.</summary>
    public int FailReads
    {
        get => Volatile.Read(ref _failReads);
        set => Volatile.Write(ref _failReads, value);
    }

    /// <summary>0보다 크면 <see cref="FailReads"/>는 파일의 이 위치 이상에서 시작하는 스트림 읽기에만 걸리고 열기에는 걸리지 않는다.</summary>
    public long FailReadsFrom { get; set; }

    /// <summary>0보다 크면 스트림 읽기 한 번이 돌려주는 바이트를 이만큼까지로 줄인다. 짧게 읽기는 Stream이 허용하는 동작이다.</summary>
    public int MaxReadBytes { get; set; }

    /// <summary>세그먼트 파일을 읽으려고 열 때 가짜 시계로 걸리는 시간.</summary>
    public TimeSpan OpenReadDelay { get; set; }

    public ManualResetEventSlim FlushReleased { get; } = new(false);

    /// <summary>내려 쓰기가 멈춰 있는 동안 켜진다.</summary>
    public ManualResetEventSlim FlushHeld { get; } = new(false);

    /// <summary>정하면 이 이름의 세그먼트 파일에 쓰는 내려 쓰기가 늘 실패한다.</summary>
    public string? BrokenFile { get; set; }

    /// <summary>켜져 있으면 파일 길이 되돌리기가 실패한다.</summary>
    public bool FailSetLength { get; set; }

    public int SetLengthCalls { get; private set; }

    /// <summary>내려 쓰기를 시도한 시각(성공·실패 모두).</summary>
    public IReadOnlyList<DateTimeOffset> FlushTimes
    {
        get
        {
            lock (_gate)
            {
                return [.. _flushTimes];
            }
        }
    }

    public string Path => _inner.Path;

    public void ReleaseFlush() => FlushReleased.Set();

    public IReadOnlyList<string>? ListFiles() => _inner.ListFiles();

    public void Create() => _inner.Create();

    public Stream OpenRead(string name)
    {
        if (!name.EndsWith(".wal", StringComparison.Ordinal))
        {
            return _inner.OpenRead(name);
        }

        var scripted = ScriptedFile is null || string.Equals(ScriptedFile, name, StringComparison.OrdinalIgnoreCase);
        if (scripted && OpenReadDelay > TimeSpan.Zero)
        {
            Task.Delay(OpenReadDelay, Clock).Wait();
        }

        if (scripted && OpenReadFailure is { } failure)
        {
            throw failure;
        }

        if (FailReadsFrom <= 0)
        {
            ThrowIfReadFails();
        }

        return new ScriptedReadStream(this, _inner.OpenRead(name));
    }

    // 남은 실패 횟수가 있으면 하나 줄이고 던진다.
    private void ThrowIfReadFails()
    {
        int left;
        do
        {
            left = Volatile.Read(ref _failReads);
            if (left <= 0)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref _failReads, left - 1, left) != left);

        throw new IOException("읽기 오류");
    }

    public IWalFileWriter CreateNew(string name) => new ScriptedWriter(this, _inner.CreateNew(name), name);

    public void Replace(string name, ReadOnlySpan<byte> content) => _inner.Replace(name, content);

    public void Delete(string name) => _inner.Delete(name);

    private void BeforeFlush()
    {
        lock (_gate)
        {
            _flushTimes.Add(Clock.GetUtcNow());
        }

        if (HoldFlush)
        {
            FlushHeld.Set();
            Assert.True(FlushReleased.Wait(TimeSpan.FromSeconds(30)), "시험이 내려 쓰기를 풀지 않았습니다");
        }

        if (FlushDelay > TimeSpan.Zero)
        {
            Task.Delay(FlushDelay, Clock).Wait();
        }

        if (FailFlushes < 0 || Interlocked.Increment(ref _failedFlushes) <= FailFlushes)
        {
            throw FlushError ?? new IOException("디스크 오류");
        }
    }

    private sealed class ScriptedWriter(ScriptedWalFolder owner, IWalFileWriter inner, string name) : IWalFileWriter
    {
        public long Length => inner.Length;

        public void Append(ReadOnlySpan<byte> bytes) => inner.Append(bytes);

        public void Flush()
        {
            owner.BeforeFlush();
            if (string.Equals(owner.BrokenFile, name, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("망가진 파일");
            }

            inner.Flush();
        }

        public void SetLength(long length)
        {
            owner.SetLengthCalls++;
            if (owner.FailSetLength)
            {
                throw new IOException("길이 되돌리기 실패");
            }

            inner.SetLength(length);
        }

        public void Dispose() => inner.Dispose();
    }

    /// <summary>세그먼트 파일 읽기 스트림. 읽을 때마다 <see cref="FailReads"/>를 확인하고, 정하면 한 번에 읽는 양을 줄인다.</summary>
    private sealed class ScriptedReadStream(ScriptedWalFolder owner, Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            BeforeRead();
            return inner.Read(buffer, offset, Cap(count));
        }

        public override int Read(Span<byte> buffer)
        {
            BeforeRead();
            return inner.Read(buffer[..Cap(buffer.Length)]);
        }

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        private void BeforeRead()
        {
            if (inner.Position >= owner.FailReadsFrom)
            {
                owner.ThrowIfReadFails();
            }
        }

        private int Cap(int count) => owner.MaxReadBytes > 0 ? Math.Min(count, owner.MaxReadBytes) : count;

        public override void Flush() => inner.Flush();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
