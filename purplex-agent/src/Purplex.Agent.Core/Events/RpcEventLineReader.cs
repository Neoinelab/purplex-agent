using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>NDJSON 한 줄을 RPC 이벤트로 읽는다. 읽지 못한 줄은 버리고 바이트 길이만 로그에 남긴다(RPC-001 BR-28).</summary>
public sealed class RpcEventLineReader
{
    private readonly EventLineParser<RpcEventEntry> _lines;

    public RpcEventLineReader(IAgentLog log)
    {
        _lines = new EventLineParser<RpcEventEntry>(log, RpcEntryBuilder.Build);
    }

    public long FailedCount => _lines.FailedCount;

    public bool TryRead(ReadOnlySpan<byte> line, out RpcEventEntry? entry) => _lines.TryRead(line, out entry);
}
