using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>경로가 있는 드라이브의 전체·남은 용량. health의 디스크 사용률과 로그 수준 변경의 디스크 확인이 같은 읽기를 쓴다.</summary>
internal static class DriveSpaceReader
{
    public static DiskSpace Of(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path)) ?? throw new InvalidOperationException("드라이브를 알 수 없습니다");
        var drive = new DriveInfo(root);
        return new DiskSpace(drive.TotalSize, drive.AvailableFreeSpace);
    }
}
