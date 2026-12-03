using System.IO.Compression;
using System.Text;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.LogRetention;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>로그 정리 시험이 같이 쓰는 값. 오늘은 2026-12-02, 기본 보관 30일·압축 7일·기준 95%이다.</summary>
public static class RetentionSamples
{
    public const string MainFolder = @"C:\ProgramData\PurpleXAgent\logs";
    public const string SentFolder = @"C:\ProgramData\PurpleXAgent\sent-logs";

    public static DateOnly Today { get; } = new(2026, 12, 2);

    public static RetentionPolicy DefaultPolicy { get; } = new() { RetentionDays = 30, CompressAfterDays = 7 };

    /// <summary>전체 경로의 파일 이름으로 정리 대상을 만든다. 보낸 기록 이름이면 보낸 기록 규칙, 아니면 agent-.log 규칙으로 읽는다.</summary>
    public static RetentionTarget Target(string fullPath, long length = 0)
    {
        var name = Path.GetFileName(fullPath);
        var matcher = name.Contains("-sent-", StringComparison.OrdinalIgnoreCase)
            ? RetentionNameMatcher.ForSentEvents()
            : RetentionNameMatcher.ForMainLog(Path.Combine(MainFolder, "agent-.log"));
        var parsed = matcher.Match(name) ?? throw new ArgumentException($"정리 대상 이름이 아닙니다: {name}");
        return new RetentionTarget { FullPath = fullPath, Date = parsed.Date, IsCompressed = parsed.IsCompressed, Length = length };
    }

    public static byte[] Unzip(string gzPath)
    {
        using var input = File.OpenRead(gzPath);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var buffer = new MemoryStream();
        gzip.CopyTo(buffer);
        return buffer.ToArray();
    }

    public static void WriteGzip(string path, string text)
    {
        using var output = File.Create(path);
        using var gzip = new GZipStream(output, CompressionLevel.Fastest);
        gzip.Write(Encoding.UTF8.GetBytes(text));
    }
}

/// <summary>가짜 저장소·가짜 드라이브 위에서 회차를 돌리는 도구. 경로는 메모리 속 가짜 폴더다.</summary>
public sealed class RetentionRig
{
    public RetentionRig(RetentionPolicy? policy = null, int threshold = 95)
    {
        Round = new LogRetentionRound(
            new RetentionOptions
            {
                MainLogPath = Path.Combine(RetentionSamples.MainFolder, "agent-.log"),
                SentFolder = RetentionSamples.SentFolder,
                Policy = policy ?? RetentionSamples.DefaultPolicy,
                ThresholdPercent = threshold,
            },
            new RetentionDiskPorts(Store, Drive),
            Log);
    }

    public FakeLogFileStore Store { get; } = new();

    public ScriptedFolderDrive Drive { get; } = new(50);

    public ListAgentLog Log { get; } = new();

    public LogRetentionRound Round { get; }

    public RetentionRig Main(params string[] names)
    {
        foreach (var name in names)
        {
            Store.Add(RetentionSamples.MainFolder, name);
        }

        return this;
    }

    public RetentionRig Sent(params string[] names)
    {
        foreach (var name in names)
        {
            Store.Add(RetentionSamples.SentFolder, name);
        }

        return this;
    }

    public RetentionRoundResult Run(CancellationToken stop = default) => Round.Run(RetentionSamples.Today, stop);

    public int CountOfLog(string text) => Log.All.Count(line => line == text);

    public IReadOnlyList<string> RemovedNames() => Store.Removed.Select(path => Path.GetFileName(path)).ToList();

    public IReadOnlyList<string> CompressedNames() => Store.Compressed.Select(path => Path.GetFileName(path)).ToList();
}

/// <summary>실제 임시 폴더와 실제 파일 저장소로 회차를 돌리는 도구. 드라이브 용량만 가짜다.</summary>
public sealed class RealRetentionRig : IDisposable
{
    private readonly TempFolder _temp = new();

    public RealRetentionRig(Func<Stream, CancellationToken, Stream>? wrapOutput = null)
    {
        LogsFolder = _temp.CreateDirectory("logs");
        SentFolder = _temp.PathOf("sent-logs");
        var store = wrapOutput is null ? new LogFileStore() : new LogFileStore(wrapOutput);
        Round = new LogRetentionRound(
            new RetentionOptions
            {
                MainLogPath = Path.Combine(LogsFolder, "agent-.log"),
                SentFolder = SentFolder,
                Policy = RetentionSamples.DefaultPolicy,
                ThresholdPercent = 95,
            },
            new RetentionDiskPorts(store, Drive),
            Log);
    }

    public string LogsFolder { get; }

    public string SentFolder { get; }

    public ScriptedFolderDrive Drive { get; } = new(50);

    public ListAgentLog Log { get; } = new();

    public LogRetentionRound Round { get; }

    public string PathOf(string name) => Path.Combine(LogsFolder, name);

    public string Write(string name, byte[] content)
    {
        var path = PathOf(name);
        File.WriteAllBytes(path, content);
        return path;
    }

    public string Write(string name, string text) => Write(name, new UTF8Encoding(false).GetBytes(text));

    public IReadOnlyList<string> FileNames() =>
        Directory.GetFiles(LogsFolder).Select(path => Path.GetFileName(path)!).OrderBy(name => name, StringComparer.Ordinal).ToList();

    public RetentionRoundResult Run(CancellationToken stop = default) => Round.Run(RetentionSamples.Today, stop);

    public void Dispose() => _temp.Dispose();
}

/// <summary>첫 쓰기에서 정한 바이트 수를 넘기면 실패하거나 멈춤을 요청하는 출력 감싸개(압축 쓰기 실패 흉내).</summary>
public sealed class FaultyOutputStream : Stream
{
    private readonly Stream _inner;
    private readonly long _limit;
    private readonly Action _fault;
    private long _written;

    public FaultyOutputStream(Stream inner, long limit, Action fault)
    {
        _inner = inner;
        _limit = limit;
        _fault = fault;
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush() => _inner.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
    {
        _inner.Write(buffer, offset, count);
        _written += count;
        if (_written >= _limit)
        {
            _fault();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
