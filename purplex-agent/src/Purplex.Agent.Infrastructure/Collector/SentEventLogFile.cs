using System.Text;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Infrastructure.Collector;

/// <summary>보낸 이벤트 기록이 쓰는 협력자 셋. Disk가 막으면 줄을 버린다.</summary>
public sealed record SentEventLogPorts(TimeProvider Clock, IAgentLog Log, LogDiskGate Disk);

/// <summary>ProgramDataDirectory 아래 sent-logs 폴더. Enabled가 거짓이면 폴더도 파일도 만들지 않는다(COLL-001 BR-69).</summary>
public sealed record SentEventLogPlace(string ProgramDataDirectory, bool Enabled);

/// <summary>
/// 보낸 이벤트 기록 파일(COLL-001 BR-70~BR-72). 보내기를 기다리게 하지 않으려고 줄을 모았다가 시계의 타이머로 1초 안에 쓴다.
/// 쓰지 못한 줄은 버리고 경고 L412는 원인이 바뀔 때만 남긴다. 멈출 때(DisposeAsync) 남은 줄을 쓴다.
/// </summary>
public sealed class SentEventLogFile : ISentEventLog, IAsyncDisposable, IDisposable
{
    private const string FolderName = "sent-logs";
    private static readonly TimeSpan FlushDelay = TimeSpan.FromSeconds(1);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly object _gate = new();
    private readonly object _writeGate = new();
    private readonly List<SentEventRecord> _pending = [];
    private readonly SentEventLogPlace _place;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly LogDiskGate _disk;
    private ITimer? _timer;
    private string? _lastFailure;
    private bool _disposed;

    public SentEventLogFile(SentEventLogPlace place, SentEventLogPorts ports)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(ports);
        _place = place;
        (_clock, _log, _disk) = ports;
    }

    private string Folder => Path.Combine(_place.ProgramDataDirectory, FolderName);

    public void Add(SentEventRecord record)
    {
        if (!_place.Enabled)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _pending.Add(record);
            // 타이머는 줄이 있을 때만 건다. 기록할 것이 없는 동안 시계에 타이머를 남기지 않으려는 것이다.
            _timer ??= _clock.CreateTimer(_ => Flush(), null, FlushDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>남은 줄을 쓰고 더 받지 않는다. 컨테이너가 동기로 정리할 때도 같은 일을 한다.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }

        Flush();
    }

    private void Flush()
    {
        List<SentEventRecord> lines;
        lock (_gate)
        {
            lines = [.. _pending];
            _pending.Clear();
            _timer?.Dispose();
            _timer = null;
        }

        if (lines.Count == 0)
        {
            return;
        }

        lock (_writeGate)
        {
            foreach (var group in lines.GroupBy(PathOf, StringComparer.OrdinalIgnoreCase))
            {
                Write(group.Key, group);
            }
        }
    }

    private string PathOf(SentEventRecord record)
    {
        var localDate = TimeZoneInfo.ConvertTime(record.SentAt, _clock.LocalTimeZone).DateTime;
        return Path.Combine(Folder, SentEventLine.FileName(record.Channel, localDate));
    }

    private void Write(string path, IEnumerable<SentEventRecord> records)
    {
        if (_disk.Room() != LogDiskRoom.All)
        {
            WarnOnce(CollectorLogText.SentLogDiskLimit(path));
            return;
        }

        var text = string.Concat(records.Select(SentEventLine.Format));
        try
        {
            Directory.CreateDirectory(Folder);
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var bytes = Utf8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            _lastFailure = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 기록 실패는 전송 결과를 바꾸지 않는다. 같은 원인이 이어지면 경고를 되풀이하지 않는다(BR-72).
            WarnOnce(CollectorLogText.SentLogFailed(path, exception));
        }
    }

    private void WarnOnce(string warning)
    {
        if (!string.Equals(warning, _lastFailure, StringComparison.Ordinal))
        {
            _lastFailure = warning;
            _log.Warning(warning);
        }
    }
}
