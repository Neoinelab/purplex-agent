using System.Globalization;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>처리 수는 1초·정시 칸, 유실 수는 10초 칸으로 세는 방법(PORTAL-001 BR-50~BR-51). 읽는 시각은 호출하는 쪽이 정한다.</summary>
public sealed class PortalEventCounterTests
{
    private static DateTimeOffset At(string utc) =>
        DateTimeOffset.ParseExact(utc, "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    // Scenario: PORTAL-001/S-54 초·분 숫자는 1초 칸을 더한 값이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-54")]
    public void Read_TwoSecondSamples_SumsSlotsIntoSecondAndMinute()
    {
        var counter = new PortalEventCounter();
        counter.Observe(At("2026-11-19 10:00:01.000"), 3, 0);
        counter.Observe(At("2026-11-19 10:00:02.000"), 5, 0);

        var counts = counter.Read(At("2026-11-19 10:00:02.100"));

        Assert.Equal(2, counts.EventsPerSecond);
        Assert.Equal(5, counts.EventsPerMinute);
        Assert.Equal(5, counts.EventsPerHour);
        Assert.Equal(5, counts.AcceptedPerDay);
    }

    // Scenario: PORTAL-001/S-55 시간과 하루 숫자는 창을 벗어난 칸을 뺀다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-55")]
    public void Read_SlotsOutsideWindow_AreDropped()
    {
        var counter = new PortalEventCounter();
        counter.Observe(At("2026-11-19 09:10:01.000"), 10, 2);
        counter.Observe(At("2026-11-19 09:10:10.000"), 10, 2);
        counter.Observe(At("2026-11-20 08:30:01.000"), 14, 3);
        counter.Observe(At("2026-11-20 08:30:10.000"), 14, 3);

        var beforeDrop = counter.Read(At("2026-11-20 08:59:59.000"));
        var atDrop = counter.Read(At("2026-11-20 09:00:00.000"));
        var later = counter.Read(At("2026-11-20 09:30:01.000"));

        Assert.Equal((14, 1, 4), (beforeDrop.AcceptedPerDay, beforeDrop.FailedCountHour, beforeDrop.EventsPerHour));
        Assert.Equal((4, 1, 4), (atDrop.AcceptedPerDay, atDrop.FailedCountHour, atDrop.EventsPerHour));
        Assert.Equal(0, later.EventsPerHour);
    }
}
