using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>폴더가 실제로 놓인 볼륨의 용량. DriveInfo는 네트워크 경로를 읽지 못하고, 다른 볼륨을 붙인 폴더에서는 바깥 드라이브를 읽는다.</summary>
internal static partial class DriveNativeMethods
{
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetDiskFreeSpaceExW(string folder, out ulong available, out ulong total, out ulong free);
}
