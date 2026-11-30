namespace Purplex.Agent.Core.Collector;

/// <summary>protobuf Timestamp에 옮길 초와 나노초(COLL-001 BR-25).</summary>
public sealed record CollectorTimestamp(long Seconds, int Nanos)
{
    /// <summary>DLL이 찍은 Unix 밀리초를 나눈다. 초는 내림 몫이라 나노초는 늘 0 이상이다.</summary>
    public static CollectorTimestamp FromMilliseconds(long milliseconds)
    {
        var seconds = Math.DivRem(milliseconds, 1000, out var rest);
        if (rest < 0)
        {
            seconds -= 1;
            rest += 1000;
        }

        return new CollectorTimestamp(seconds, (int)(rest * 1_000_000));
    }
}
