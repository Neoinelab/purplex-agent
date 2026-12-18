using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class DllEventLossCounterTests
{
    [Fact]
    [Trait("Scenario", "PORTAL-005/S-01")]
    public void Observe_RepeatedReportsAndSeparateProcesses_AddsOnlyIncreases()
    {
        var counter = new DllEventLossCounter();
        counter.Observe(10, 5, 2);
        counter.Observe(20, 3, 1);
        counter.Observe(10, 5, 2);
        counter.Observe(10, 6, 4);

        Assert.Equal(14, counter.Total);
    }

    [Fact]
    [Trait("Scenario", "PORTAL-005/S-01")]
    public void Observe_CounterDecreases_CountsNewValuesIndependently()
    {
        var counter = new DllEventLossCounter();
        counter.Observe(10, 5, 2);
        counter.Observe(10, 1, 4);

        Assert.Equal(10, counter.Total);
    }

    [Fact]
    [Trait("Scenario", "PORTAL-005/S-01")]
    public void Started_RepeatedStartAndNewStart_ResetsOnlyForNewStart()
    {
        var counter = new DllEventLossCounter();
        counter.Started(10, 100);
        counter.Observe(10, 5, 2);
        counter.Started(10, 100);
        counter.Observe(10, 5, 2);
        Assert.Equal(7, counter.Total);

        counter.Started(10, 200);
        counter.Observe(10, 8, 3);

        Assert.Equal(18, counter.Total);
    }
}
