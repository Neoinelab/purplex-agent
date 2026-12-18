using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

public sealed class PortalLossWindowTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1800000000);

    [Fact]
    [Trait("Scenario", "PORTAL-005/S-02")]
    public void Observe_WithinTenSeconds_PublishesOnlyAtBoundary()
    {
        var counter = new PortalEventCounter();
        counter.Observe(Start.AddSeconds(1), 3, 7);
        Assert.Equal(0, counter.Read(Start.AddSeconds(9)).FailedCountHour);

        counter.Observe(Start.AddSeconds(10), 5, 9);
        counter.Observe(Start.AddSeconds(11), 8, 12);
        var counts = counter.Read(Start.AddSeconds(11));

        Assert.Equal(9, counts.FailedCountHour);
        Assert.Equal(3, counts.EventsPerSecond);
        Assert.Equal(8, counts.AcceptedPerDay);
    }

    [Fact]
    [Trait("Scenario", "PORTAL-005/S-02")]
    public void Read_OneHourAfterBucketCloses_ExpiresLossWithoutNewEvents()
    {
        var counter = new PortalEventCounter();
        counter.Observe(Start.AddSeconds(10), 0, 9);

        Assert.Equal(9, counter.Read(Start.AddSeconds(3609)).FailedCountHour);
        Assert.Equal(0, counter.Read(Start.AddSeconds(3610)).FailedCountHour);
    }

    [Fact]
    [Trait("Scenario", "PORTAL-005/S-02")]
    public void Observe_SkippedIntervals_DoesNotRepeatOrRetainStaleSlots()
    {
        var counter = new PortalEventCounter();
        counter.Observe(Start.AddSeconds(10), 0, 9);
        counter.Observe(Start.AddSeconds(3620), 0, 11);

        Assert.Equal(2, counter.Read(Start.AddSeconds(3620)).FailedCountHour);
    }
}
