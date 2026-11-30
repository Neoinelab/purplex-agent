namespace Purplex.Agent.Core.Portal;

/// <summary>재연결 대기 계산(BR-21). 시계와 난수는 밖에서 받고, 연결 관리 루프 하나만 쓴다.</summary>
public sealed class ReconnectBackoff
{
    private readonly double _initialSeconds;
    private readonly double _maxSeconds;
    private double _baseSeconds;

    public ReconnectBackoff(int initialSec, int maxSec)
    {
        _initialSeconds = initialSec;
        _maxSeconds = maxSec;
        _baseSeconds = initialSec;
    }

    /// <summary>연결 시도가 실패한 뒤 기다릴 시간. 계산한 뒤 기준 대기를 두 배(상한까지)로 늘린다.</summary>
    public TimeSpan AfterFailure(double random)
    {
        var delay = Delay(random);
        _baseSeconds = Math.Min(_baseSeconds * 2, _maxSeconds);
        return delay;
    }

    /// <summary>연결이 끊긴 뒤 기다릴 시간. 기준 대기는 늘리지 않는다.</summary>
    public TimeSpan AfterDisconnect(double random) => Delay(random);

    public void MarkConnected() => _baseSeconds = _initialSeconds;

    private TimeSpan Delay(double random) => TimeSpan.FromSeconds(_baseSeconds * (0.5 + random));
}
