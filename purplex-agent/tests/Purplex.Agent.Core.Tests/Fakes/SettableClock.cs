namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>시험이 시각을 직접 정하는 시계. 실제 대기도 타이머도 없다. Communication.Tests도 링크해서 쓴다.</summary>
public sealed class SettableClock : TimeProvider
{
    private static readonly DateTimeOffset Start = new(2026, 11, 10, 0, 0, 0, TimeSpan.Zero);
    private long _seconds;

    /// <summary>시작 시각(0초)에서 몇 초가 지난 때로 옮긴다.</summary>
    public void SetSeconds(long seconds) => Interlocked.Exchange(ref _seconds, seconds);

    public override DateTimeOffset GetUtcNow() => Start.AddSeconds(Interlocked.Read(ref _seconds));
}
