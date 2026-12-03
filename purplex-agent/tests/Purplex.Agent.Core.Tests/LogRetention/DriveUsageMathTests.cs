using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>로그 드라이브 사용률 정수 계산(LOG-001 BR-21). 계약(Core.Portal): <c>DiskUsagePercent.Of(DiskSpace)</c>는 소수점 아래를 버린 정수를, 전체가 0이면 null을 돌려준다.</summary>
public sealed class DriveUsageMathTests
{
    // Scenario: LOG-001/S-22 로그 드라이브 사용률은 소수점 아래를 버린 정수이다
    [Theory]
    [Trait("Scenario", "LOG-001/S-22")]
    [InlineData(1000, 50, 95)]
    [InlineData(1000, 51, 94)]
    [InlineData(1000, 0, 100)]
    [InlineData(1000, 1000, 0)]
    [InlineData(0, 0, -1)]
    public void Of_TotalAndFree_FloorsToWholePercentOrNull(long total, long free, int expected)
    {
        var percent = DiskUsagePercent.Of(new DiskSpace(total, free));

        Assert.Equal(expected < 0 ? null : expected, percent);
    }
}
