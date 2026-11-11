using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// NDJSON 한 줄을 이벤트로 읽는 공통 흐름. 줄을 항목으로 바꾸는 규칙은 호출한 쪽이 넘긴다.
/// 읽지 못한 줄은 내용을 로그에 남기지 않고(개인 정보) 바이트 길이만 남긴다.
/// </summary>
internal sealed class EventLineParser<TEntry>
    where TEntry : class
{
    private readonly IAgentLog _log;
    private readonly Func<EntryFields, TEntry> _build;
    private long _failedCount;

    public EventLineParser(IAgentLog log, Func<EntryFields, TEntry> build)
    {
        _log = log;
        _build = build;
    }

    public long FailedCount => Interlocked.Read(ref _failedCount);

    public bool TryRead(ReadOnlySpan<byte> line, out TEntry? entry)
    {
        try
        {
            using var document = JsonDocument.Parse(line.ToArray());
            entry = _build(new EntryFields(document.RootElement));
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // 값에 잘못된 UTF-8이 있으면 GetString이 InvalidOperationException을 던진다.
            return Drop(line.Length, out entry);
        }
    }

    private bool Drop(int length, out TEntry? entry)
    {
        Interlocked.Increment(ref _failedCount);
        _log.Warning($"읽지 못한 이벤트 줄을 버렸습니다 ({length.ToString(CultureInfo.InvariantCulture)}바이트)");
        entry = null;
        return false;
    }
}
