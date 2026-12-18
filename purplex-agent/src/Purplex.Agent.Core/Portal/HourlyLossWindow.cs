namespace Purplex.Agent.Core.Portal;

/// <summary>완료된 10초 칸 360개의 유실 수를 기억한다(PORTAL-005 BR-5·BR-6).</summary>
internal sealed class HourlyLossWindow
{
    private const int SlotCount = 360;
    private readonly (long Key, long Lost)[] _slots = new (long, long)[SlotCount];
    private long? _boundary;
    private long _previous;

    public void Observe(DateTimeOffset at, long total)
    {
        var seconds = at.ToUnixTimeSeconds();
        var boundary = seconds / 10;
        _boundary ??= boundary - (seconds % 10 == 0 ? 1 : 0);
        if (boundary <= _boundary)
        {
            return;
        }

        var key = boundary - 1;
        _slots[Index(key)] = (key, Math.Max(0, total - _previous));
        _previous = total;
        _boundary = boundary;
    }

    public long Read(DateTimeOffset now)
    {
        var latest = now.ToUnixTimeSeconds() / 10 - 1;
        long total = 0;
        for (var key = latest - SlotCount + 1; key <= latest; key++)
        {
            var slot = _slots[Index(key)];
            total += slot.Key == key ? slot.Lost : 0;
        }

        return total;
    }

    private static int Index(long key) => (int)((key % SlotCount + SlotCount) % SlotCount);
}
