namespace Purplex.Agent.Core.Portal;

/// <summary>프로세스·디스크·메모리 사용량 원천. 구하지 못하면 예외를 던진다.</summary>
public interface IResourceMeter
{
    DateTimeOffset ProcessStartedAt { get; }

    int LogicalProcessors { get; }

    TimeSpan ProcessorTime();

    DiskSpace Disk();

    MemoryUse Memory();
}
