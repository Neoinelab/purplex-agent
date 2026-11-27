using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>재연결 대기 계산(PORTAL-001 BR-21). 난수는 밖에서 받는다.</summary>
public sealed class ReconnectBackoffTests
{
    // Scenario: PORTAL-001/S-20 실패가 이어지면 기준 대기가 두 배씩 늘다 60초에서 멈춘다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-20")]
    public void AfterFailure_EightFailures_DoublesUpToMax()
    {
        var backoff = new ReconnectBackoff(1, 60);

        var delays = Enumerable.Range(0, 8).Select(_ => backoff.AfterFailure(0.5).TotalSeconds).ToArray();

        Assert.Equal([1d, 2d, 4d, 8d, 16d, 32d, 60d, 60d], delays);
    }

    // Scenario: PORTAL-001/S-21 대기는 기준 대기에 0.5+r을 곱한 값이다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-21")]
    [InlineData(1, 0, 0.5)]
    [InlineData(1, 0.5, 1.0)]
    [InlineData(1, 0.999, 1.499)]
    [InlineData(60, 0, 30.0)]
    [InlineData(60, 0.999, 89.94)]
    public void AfterDisconnect_BaseAndRandom_MultipliesByHalfPlusR(int baseSeconds, double random, double expected)
    {
        var backoff = new ReconnectBackoff(baseSeconds, 3600);

        var delay = backoff.AfterDisconnect(random);

        Assert.Equal(expected, delay.TotalSeconds, 3);
    }

    // Scenario: PORTAL-001/S-22 연결에 성공하면 기준 대기가 시작값으로 돌아간다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-22")]
    public void MarkConnected_AfterFailures_ResetsBaseToInitial()
    {
        var backoff = new ReconnectBackoff(1, 60);
        for (var failure = 0; failure < 4; failure++)
        {
            backoff.AfterFailure(0.5);
        }

        backoff.MarkConnected();
        var delay = backoff.AfterDisconnect(0.5);

        Assert.Equal(1.0, delay.TotalSeconds, 3);
    }

    // Scenario: PORTAL-001/S-23 시작값과 상한을 바꾸면 그 값으로 계산한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-23")]
    public void AfterFailure_CustomInitialAndMax_UsesThem()
    {
        var backoff = new ReconnectBackoff(5, 12);

        var delays = Enumerable.Range(0, 4).Select(_ => backoff.AfterFailure(0.5).TotalSeconds).ToArray();

        Assert.Equal([5d, 10d, 12d, 12d], delays);
    }
}
