using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Wal;

/// <summary>쓰고 난 뒤의 드라이브 사용률 판단(PIPE-001 BR-41). 반올림하지 않으려고 정수로 비교한다.</summary>
public static class WalDiskGuard
{
    /// <summary>(전체 − 남음 + 묶음) ÷ 전체 × 100 &lt; 상한이면 참. 전체를 모르면(0 이하) 막지 않는다.</summary>
    public static bool Allows(DiskSpace space, long batchBytes, int maxDiskUsagePercent)
    {
        if (space.TotalBytes <= 0)
        {
            return true;
        }

        var used = (Int128)space.TotalBytes - space.FreeBytes + batchBytes;
        return used * 100 < (Int128)maxDiskUsagePercent * space.TotalBytes;
    }

    /// <summary>L502에 적는 쓰고 난 뒤의 사용률(%).</summary>
    public static double UsagePercent(DiskSpace space, long batchBytes) =>
        space.TotalBytes <= 0 ? 0 : (double)(space.TotalBytes - space.FreeBytes + batchBytes) / space.TotalBytes * 100;
}
