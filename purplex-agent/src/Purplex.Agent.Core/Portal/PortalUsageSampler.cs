using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal;

/// <summary>health 응답 때 사용률 세 개를 구한다. 구하지 못한 값은 -1이고, 경고는 성공할 때까지 항목마다 한 번만 남긴다(BR-48).</summary>
public sealed class PortalUsageSampler
{
    private readonly object _gate = new();
    private readonly IResourceMeter _meter;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly HashSet<string> _failing = [];
    private DateTimeOffset _previousAt;
    private TimeSpan _previousCpu;
    private bool _started;

    public PortalUsageSampler(IResourceMeter meter, TimeProvider clock, IAgentLog log)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(log);
        _meter = meter;
        _clock = clock;
        _log = log;
    }

    public PortalUsage Sample()
    {
        lock (_gate)
        {
            var cpu = Measure("CPU", SampleCpu);
            var disk = Measure("디스크", () => PortalUsageMath.Disk(_meter.Disk()));
            var memory = Measure("메모리", () => PortalUsageMath.Memory(_meter.Memory()));
            return new PortalUsage(cpu, disk, memory);
        }
    }

    /// <summary>이전 응답부터 지금까지의 구간으로 계산한다. 첫 응답이면 프로세스 시작부터다.</summary>
    private double SampleCpu()
    {
        var now = _clock.GetUtcNow();
        var cpu = _meter.ProcessorTime();
        var since = _started ? _previousAt : _meter.ProcessStartedAt;
        var usage = PortalUsageMath.Cpu(cpu - _previousCpu, now - since, _meter.LogicalProcessors);
        (_started, _previousAt, _previousCpu) = (true, now, cpu);
        return usage;
    }

    private double Measure(string item, Func<double> read)
    {
        try
        {
            var value = read();
            _failing.Remove(item);
            return value;
        }
        catch (Exception exception)
        {
            if (_failing.Add(item))
            {
                _log.Warning(PortalLogText.UsageUnavailable(item, exception));
            }

            return PortalUsageMath.Unavailable;
        }
    }
}
