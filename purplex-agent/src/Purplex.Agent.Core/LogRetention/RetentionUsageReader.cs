using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 드라이브 묶음의 사용률을 구한다. 구하지 못하면 null이고 L607을 드라이브마다 성공할 때까지 한 번만 남긴다(LOG-001 BR-26).
/// 모르는 상태에서 파일을 지우지 않으려고, 호출하는 쪽은 null이면 적극 정리를 멈춘다.
/// </summary>
internal sealed class RetentionUsageReader
{
    private const string ZeroTotal = "전체 용량 0";

    private readonly IFolderDriveUsage _drives;
    private readonly RetentionWarnings _warnings;

    public RetentionUsageReader(IFolderDriveUsage drives, RetentionWarnings warnings)
    {
        _drives = drives;
        _warnings = warnings;
    }

    public int? Read(DriveGroup group)
    {
        try
        {
            var percent = DiskUsagePercent.Of(_drives.Read(group.Folders[0]));
            if (percent is null)
            {
                _warnings.UsageUnknown(group.Root, ZeroTotal);
                return null;
            }

            _warnings.UsageKnown(group.Root);
            return percent;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            _warnings.UsageUnknown(group.Root, failure.GetType().Name);
            return null;
        }
    }
}
