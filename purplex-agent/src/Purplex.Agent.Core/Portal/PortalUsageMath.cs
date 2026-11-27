namespace Purplex.Agent.Core.Portal;

public readonly record struct DiskSpace(long TotalBytes, long FreeBytes);

public readonly record struct MemoryUse(long WorkingSetBytes, long PhysicalBytes);

/// <summary>사용률 계산식(BR-48). 구하지 못하는 입력이면 예외를 던지고, 0으로 바꾸는 일은 <see cref="PortalUsageSampler"/>가 맡는다.</summary>
public static class PortalUsageMath
{
    private const decimal Hundred = 100m;

    /// <summary>지난 시간이 0이면 나눌 수 없으므로 0이다.</summary>
    public static double Cpu(TimeSpan cpuTime, TimeSpan elapsed, int processors)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processors);
        if (elapsed <= TimeSpan.Zero)
        {
            return 0;
        }

        var ratio = (decimal)cpuTime.Ticks / ((decimal)elapsed.Ticks * processors);
        return Percent(ratio * Hundred);
    }

    public static double Disk(DiskSpace disk)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(disk.TotalBytes);
        return Percent((disk.TotalBytes - disk.FreeBytes) * Hundred / disk.TotalBytes);
    }

    public static double Memory(MemoryUse memory)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(memory.PhysicalBytes);
        return Percent(memory.WorkingSetBytes * Hundred / memory.PhysicalBytes);
    }

    /// <summary>둘째 자리까지 반올림(0.5는 올림)한 값. 메시지를 만들 때도 같은 규칙을 쓴다.</summary>
    public static double Round(double percent) => Percent((decimal)percent);

    private static double Percent(decimal value) =>
        (double)Math.Round(Math.Clamp(value, 0m, Hundred), 2, MidpointRounding.AwayFromZero);
}
