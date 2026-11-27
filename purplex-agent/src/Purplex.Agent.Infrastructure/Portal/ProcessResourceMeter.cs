using System.Diagnostics;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>에이전트 프로세스와 컴퓨터의 사용량 원천(BR-48). 디스크는 ProgramData 폴더가 있는 드라이브를 잰다.</summary>
public sealed class ProcessResourceMeter : IResourceMeter
{
    private readonly string _diskPath;

    public ProcessResourceMeter(string diskPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(diskPath);
        _diskPath = diskPath;
    }

    public DateTimeOffset ProcessStartedAt
    {
        get
        {
            using var process = Process.GetCurrentProcess();
            return new DateTimeOffset(process.StartTime.ToUniversalTime());
        }
    }

    public int LogicalProcessors => Environment.ProcessorCount;

    public TimeSpan ProcessorTime()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime;
    }

    public DiskSpace Disk() => DriveSpaceReader.Of(_diskPath);

    public MemoryUse Memory()
    {
        using var process = Process.GetCurrentProcess();
        return new MemoryUse(process.WorkingSet64, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }
}
