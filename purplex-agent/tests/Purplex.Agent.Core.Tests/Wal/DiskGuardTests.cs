using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>쓰고 난 뒤의 드라이브 사용률 판단(PIPE-001 BR-41).</summary>
public sealed class DiskGuardTests
{
    // Scenario: PIPE-001/S-40 쓰고 난 뒤의 사용률이 상한 이상이면 막는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-40")]
    [InlineData(100000000000L, 11000000000L, 90, 500000000L, true)]
    [InlineData(100000000000L, 11000000000L, 90, 1000000000L, false)]
    [InlineData(100000000000L, 9000000000L, 90, 1000000L, false)]
    [InlineData(100000000000L, 1000L, 100, 999L, true)]
    [InlineData(100000000000L, 1000L, 100, 1000L, false)]
    public void Allows_UsageAfterBatch_ComparesWithoutRounding(long total, long free, int limit, long batch, bool allowed)
    {
        var space = new DiskSpace(total, free);

        var result = WalDiskGuard.Allows(space, batch, limit);

        Assert.Equal(allowed, result);
    }
}
