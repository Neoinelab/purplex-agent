using System.ComponentModel;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>경로가 있는 볼륨의 전체·남은 용량. health의 디스크 사용률, WAL과 로그의 디스크 확인이 같은 읽기를 쓴다.</summary>
internal static class DriveSpaceReader
{
    public static DiskSpace Of(string path)
    {
        var folder = Path.GetFullPath(path);
        // 아직 만들지 않은 폴더나 파일 경로면 있는 폴더까지 올라간다.
        while (!Directory.Exists(folder))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new IOException("드라이브를 알 수 없습니다");
        }

        // 네트워크 경로는 끝에 역슬래시가 있어야 읽는다.
        var target = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        if (!DriveNativeMethods.GetDiskFreeSpaceExW(target, out var available, out var total, out _))
        {
            throw new IOException("드라이브 용량을 읽지 못했습니다", new Win32Exception(Marshal.GetLastPInvokeError()));
        }

        return new DiskSpace((long)total, (long)available);
    }
}
