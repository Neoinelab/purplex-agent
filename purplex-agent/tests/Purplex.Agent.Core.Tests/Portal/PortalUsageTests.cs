using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>CPU·디스크·메모리 사용률 계산식과 구하지 못할 때의 -1(PORTAL-001 BR-48).</summary>
public sealed class PortalUsageTests
{
    private const long Mega = 1024L * 1024;
    private const long Giga = 1024L * Mega;

    // Scenario: PORTAL-001/S-52 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-52")]
    [InlineData(2, 10, 4, 5)]
    [InlineData(1, 3, 8, 4.17)]
    public void Cpu_ProcessorTime_DividedByElapsedAndProcessors(double cpuSeconds, double elapsedSeconds, int processors, double expected)
    {
        var usage = PortalUsageMath.Cpu(TimeSpan.FromSeconds(cpuSeconds), TimeSpan.FromSeconds(elapsedSeconds), processors);

        Assert.Equal(expected, usage);
    }

    // Scenario: PORTAL-001/S-52 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-52")]
    [InlineData(100 * Giga, 25 * Giga, 75)]
    [InlineData(3, 2, 33.33)]
    public void Disk_TotalAndFree_ReturnsUsedPercent(long total, long free, double expected)
    {
        var usage = PortalUsageMath.Disk(new DiskSpace(total, free));

        Assert.Equal(expected, usage);
    }

    // Scenario: PORTAL-001/S-52 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-52")]
    [InlineData(512 * Mega, 16384 * Mega, 3.13)]
    [InlineData(1 * Mega, 800 * Mega, 0.13)]
    public void Memory_WorkingSetOverPhysical_ReturnsPercent(long workingSet, long physical, double expected)
    {
        var usage = PortalUsageMath.Memory(new MemoryUse(workingSet, physical));

        Assert.Equal(expected, usage);
    }

    // Scenario: PORTAL-001/S-52 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-52")]
    [InlineData(-1, -1)]
    [InlineData(0, 0)]
    public void Round_UnavailableAndZero_StayDistinct(double value, double expected)
    {
        Assert.Equal(expected, PortalUsageMath.Round(value));
    }

    // Scenario: PORTAL-001/S-52 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-52")]
    public void Cpu_NoElapsedTime_ReturnsUnavailable()
    {
        Assert.Equal(PortalUsageMath.Unavailable, PortalUsageMath.Cpu(TimeSpan.FromSeconds(1), TimeSpan.Zero, 4));
    }

    // Scenario: PORTAL-001/S-53 사용률을 구하지 못하면 -1을 보내고 경고는 다시 성공할 때까지 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-53")]
    public void Sample_DiskFailsThenRecovers_SendsMinusOneAndWarnsOncePerFailureRun()
    {
        var meter = new FakeResourceMeter { DiskScript = [new IOException("busy"), new IOException("busy"), new DiskSpace(100 * Giga, 25 * Giga), new IOException("busy")] };
        var log = new ListAgentLog();
        var sampler = new PortalUsageSampler(meter, new ManualTimeProvider(), log);

        var disks = Enumerable.Range(0, 4).Select(_ => sampler.Sample().Disk).ToArray();

        Assert.Equal([-1d, -1d, 75d, -1d], disks);
        var expected = "디스크 사용률을 구하지 못해 -1로 보냅니다: IOException";
        Assert.Equal([expected, expected], log.Warnings);
    }
}
