using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Service.Health;

/// <summary>한 채널의 WAL과 그 폴더. 보호가 꺼진 채널은 이 값 자체가 없다.</summary>
public sealed record ChannelWal(EventWal Wal, IWalFolder Folder);

/// <summary>
/// 채널별 큐 숫자를 읽는다(HEALTH-001 BR-23·BR-48). 메모리 큐는 LDAP·RPC가 함께 쓰므로 이벤트의 채널로 나눠 세고,
/// 세그먼트 크기는 WAL 폴더의 세그먼트 파일 크기만 더한다(진행 위치 파일과 폴더 밖 파일은 넣지 않는다).
/// </summary>
public sealed class HealthQueueReader : IHealthQueueReader
{
    private readonly EventMemoryQueue _memory;
    private readonly ChannelWal? _ldap;
    private readonly ChannelWal? _rpc;

    public HealthQueueReader(EventMemoryQueue memory, ChannelWal? ldap, ChannelWal? rpc)
    {
        _memory = memory;
        _ldap = ldap;
        _rpc = rpc;
    }

    public ChannelQueueReading? Read(EventOrigin channel)
    {
        var source = channel == EventOrigin.Ldap ? _ldap : _rpc;
        if (source is null)
        {
            return null;
        }

        var memoryQueued = _memory.CountFor(channel);
        var wal = source.Wal;
        return new ChannelQueueReading(memoryQueued, wal.QueuedCount, wal.PendingCount, wal.WriteErrorCount, SegmentBytes(source.Folder));
    }

    // 폴더가 없으면 null이다. 세어 가는 동안 지워진 파일은 건너뛴다.
    private static long? SegmentBytes(IWalFolder folder)
    {
        IReadOnlyList<string>? names;
        try
        {
            names = folder.ListFiles();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (names is null)
        {
            return null;
        }

        long total = 0;
        foreach (var name in names.Where(name => WalSegmentHeader.NumberOf(name) is not null))
        {
            try
            {
                using var stream = folder.OpenRead(name);
                total += stream.Length;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // 그사이 지워졌거나 읽을 수 없는 파일은 크기에 넣지 않는다.
            }
        }

        return total;
    }
}
