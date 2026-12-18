namespace Purplex.Agent.Core.Portal;

/// <summary>
/// 처리 수는 1초 칸과 정시 칸으로 세고, 유실 수는 10초 칸으로 센다(PORTAL-005).
/// 서비스가 시작할 때 누적 값과 칸은 모두 0이다.
/// </summary>
public sealed class PortalEventCounter
{
    private const int SecondSlots = 3600;
    private const int DayHours = 24;

    private readonly object _gate = new();
    private readonly SlotTotals[] _seconds = new SlotTotals[SecondSlots];
    private readonly Dictionary<long, SlotTotals> _hours = [];
    private long _lastProcessed;
    private readonly HourlyLossWindow _losses = new();

    /// <summary>지난번보다 늘어난 만큼을 <paramref name="at"/> 바로 앞 1초 칸에 더한다.</summary>
    public void Observe(DateTimeOffset at, long processedTotal, long lostTotal)
    {
        lock (_gate)
        {
            var added = new SlotTotals(0, Math.Max(0, processedTotal - _lastProcessed), 0);
            _lastProcessed = processedTotal;
            _losses.Observe(at, lostTotal);
            var second = at.ToUnixTimeSeconds() - 1;
            var index = (int)(second % SecondSlots);
            var current = _seconds[index].Key == second ? _seconds[index] : default;
            _seconds[index] = current.Add(second, added);
            AddHour(second / SecondSlots, added);
        }
    }

    /// <summary>읽는 시각의 앞 칸들을 더한다. 지금 흐르는 1초는 아직 칸이 닫히지 않아 넣지 않는다.</summary>
    public PortalCounts Read(DateTimeOffset now)
    {
        lock (_gate)
        {
            var latest = now.ToUnixTimeSeconds() - 1;
            var nowHour = now.ToUnixTimeSeconds() / SecondSlots;
            var day = SumHours(nowHour);
            return new PortalCounts(SumSeconds(latest, 1).Processed, SumSeconds(latest, 60).Processed, SumSeconds(latest, SecondSlots).Processed, day.Processed, _losses.Read(now));
        }
    }

    private void AddHour(long hour, SlotTotals added)
    {
        _hours[hour] = (_hours.TryGetValue(hour, out var current) ? current : default).Add(hour, added);
        foreach (var stale in _hours.Keys.Where(key => key < hour - DayHours).ToList())
        {
            _hours.Remove(stale);
        }
    }

    private SlotTotals SumSeconds(long latest, int count)
    {
        var total = default(SlotTotals);
        for (var second = latest - count + 1; second <= latest; second++)
        {
            var slot = _seconds[(int)(((second % SecondSlots) + SecondSlots) % SecondSlots)];
            total = slot.Key == second ? total.Add(0, slot) : total;
        }

        return total;
    }

    private SlotTotals SumHours(long nowHour)
    {
        var total = default(SlotTotals);
        for (var hour = nowHour - DayHours + 1; hour <= nowHour; hour++)
        {
            total = _hours.TryGetValue(hour, out var slot) ? total.Add(0, slot) : total;
        }

        return total;
    }

    private readonly record struct SlotTotals(long Key, long Processed, long Lost)
    {
        public SlotTotals Add(long key, SlotTotals other) => new(key, Processed + other.Processed, Lost + other.Lost);
    }
}
