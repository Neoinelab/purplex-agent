using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.LogRetention;

namespace Purplex.Agent.Integration.Tests.LogRetention;

/// <summary>
/// 실제 운영체제의 드라이브 정보로 사용률을 구한다(LOG-001 BR-43). 임시 폴더가 있는 드라이브만 읽고 파일은 지우지 않는다.
/// 계약: <c>Infrastructure.LogRetention.FolderDriveUsage</c>는 public이고 인수 없는 생성자를 가지며 <c>Read(folder)</c>가 <c>DiskSpace</c>를 돌려준다.
/// </summary>
public sealed class LogDriveUsageIntegrationTests
{
    // Scenario: LOG-001/S-43 임시 폴더가 있는 실제 드라이브의 용량으로 사용률을 구한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-43")]
    public void Read_TempFolderDrive_ReturnsRealCapacityAndPercent()
    {
        using var folder = new TempFolder();

        var disk = new FolderDriveUsage().Read(folder.Root);

        Assert.True(disk.TotalBytes > 0);
        Assert.InRange(disk.FreeBytes, 0, disk.TotalBytes);
        var percent = DiskUsagePercent.Of(disk);
        Assert.NotNull(percent);
        Assert.InRange(percent.Value, 0, 100);
        var drive = new DriveInfo(Path.GetPathRoot(folder.Root)!);
        var expected = (int)((drive.TotalSize - drive.AvailableFreeSpace) * 100 / drive.TotalSize);
        Assert.InRange(Math.Abs(percent.Value - expected), 0, 1);
    }
}
