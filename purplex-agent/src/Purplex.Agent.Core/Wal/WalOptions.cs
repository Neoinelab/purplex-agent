using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Wal;

/// <summary>WAL 하나의 조정값(PIPE-001 4.7절). 기본값이 설정 기본값과 같다.</summary>
public sealed record WalOptions
{
    public required EventOrigin Channel { get; init; }

    public int ProducerCapacity { get; init; } = 32768;

    public int CommitBatchSize { get; init; } = 256;

    public int CommitIntervalMs { get; init; } = 20;

    public int MaxRecordBytes { get; init; } = 500;

    public int SegmentSizeMB { get; init; } = 1024;

    public int ConsumerRetryMs { get; init; } = 1000;

    public int MaxDiskUsagePercent { get; init; } = 95;
}

/// <summary>WAL 하나가 쓰는 바깥 자원. Drive는 PORTAL-003의 드라이브 용량 읽기를 WAL 폴더 경로로 만든 것이다.</summary>
public sealed record WalPorts(IWalFolder Folder, ILogDriveUsage Drive, TimeProvider Clock, IAgentLog Log);
