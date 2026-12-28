namespace Purplex.Agent.Core.Events;

/// <summary>전송 창구가 예상하지 못한 예외를 던졌을 때의 경고(L414). 여러 보내기 작업이 함께 써도 60초에 한 줄이다(COLL-001 BR-68).</summary>
internal sealed class UnexpectedSendWarning
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    private readonly object _gate = new();
    private readonly EventConsumerReporting _reporting;
    private DateTimeOffset? _last;

    public UnexpectedSendWarning(EventConsumerReporting reporting)
    {
        _reporting = reporting;
    }

    public TimeProvider Clock => _reporting.Clock;

    public void Write(Exception exception)
    {
        lock (_gate)
        {
            var now = _reporting.Clock.GetUtcNow();
            if (_last is { } last && now - last < Interval)
            {
                return;
            }

            _last = now;
        }

        _reporting.Log.Warning($"이벤트 전송 중 예상하지 못한 예외가 났습니다: {exception.GetType().Name}");
    }
}
