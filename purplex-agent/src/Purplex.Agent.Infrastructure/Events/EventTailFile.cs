using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Infrastructure.Events;

/// <summary>
/// 일반 이벤트를 recent-events.jsonl에 모아 쓴다(BR-89~91). 50줄이 모이거나 마지막 쓰기 뒤 1초가 지나면 쓰고,
/// 2,000줄을 넘으면 최근 1,000줄만 남긴다. 쓰기 실패는 경고만 남기고 이벤트 흐름을 막지 않는다.
/// </summary>
public sealed class EventTailFile : IRecentEventSink, IDisposable
{
    private const int BatchLines = 50;
    private const int RotateAbove = 2000;
    private const int RotateKeep = 1000;
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(1);

    private readonly object _gate = new();
    private readonly List<string> _pending = [];
    private readonly string _path;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private DateTimeOffset _lastWrite;
    private bool _disposed;

    public EventTailFile(string path, TimeProvider clock, IAgentLog log)
    {
        _path = path;
        _clock = clock;
        _log = log;
        _lastWrite = clock.GetUtcNow();
    }

    public void Append(NormalizedEvent item)
    {
        var line = ToLine(item.Source);
        lock (_gate)
        {
            _pending.Add(line);
            if (_pending.Count >= BatchLines || _clock.GetUtcNow() - _lastWrite >= MaxAge)
            {
                FlushLocked();
            }
        }
    }

    /// <summary>쌓인 줄이 있고 1초가 지났으면 쓴다. 이벤트가 끊겨도 마지막 줄이 늦지 않도록 주기 타이머가 부른다.</summary>
    public void FlushIfDue()
    {
        lock (_gate)
        {
            if (_pending.Count > 0 && _clock.GetUtcNow() - _lastWrite >= MaxAge)
            {
                FlushLocked();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            FlushLocked();
        }
    }

    private static string ToLine(LdapEventEntry entry)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("timestamp", entry.Timestamp);
            writer.WriteString("operation", entry.Operation);
            writer.WriteString("sourceIp", entry.SourceIp);
            writer.WriteString("user", entry.User);
            writer.WriteString("action", entry.Action);
            writer.WriteString("dn", entry.Dn);
            writer.WriteString("filter", entry.Filter);
            writer.WriteString("matchedRuleName", entry.MatchedRuleName);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private void FlushLocked()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var batch = _pending.ToList();
        _pending.Clear();
        _lastWrite = _clock.GetUtcNow();
        try
        {
            File.AppendAllLines(_path, batch, new UTF8Encoding(false));
            Rotate();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Warning($"최근 이벤트 파일을 쓰지 못했습니다: {exception.Message}");
        }
    }

    private void Rotate()
    {
        var lines = File.ReadAllLines(_path, Encoding.UTF8);
        if (lines.Length > RotateAbove)
        {
            File.WriteAllLines(_path, lines[^RotateKeep..], new UTF8Encoding(false));
        }
    }
}
