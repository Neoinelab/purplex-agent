namespace Purplex.Agent.Core.Portal;

/// <summary>로그 드라이브 사용률(정수 %). DEBUG 거부와 로그 정리가 같은 값을 쓰도록 계산을 한 곳에 둔다(LOG-001 BR-21).</summary>
public static class DiskUsagePercent
{
    /// <summary>(전체 − 남은) × 100 ÷ 전체에서 소수점 아래를 버린다. 전체가 0 이하이면 구할 수 없어 null이다.</summary>
    public static int? Of(DiskSpace disk)
    {
        if (disk.TotalBytes <= 0)
        {
            return null;
        }

        return (int)((disk.TotalBytes - disk.FreeBytes) * 100 / disk.TotalBytes);
    }
}
