using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>토큰 파일 복호화(읽는 쪽)와 암호화(setup이 쓰는 쪽)에 쓰는 DPAPI 호출 선언. 한 곳에 둬 구조체 정의가 갈라지지 않게 한다.</summary>
internal static partial class PortalNativeMethods
{
    // metrics:allow-params OS 시그니처가 강제한다
    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CryptUnprotectData(
        ref DataBlob dataIn,
        nint description,
        ref DataBlob entropy,
        nint reserved,
        nint prompt,
        uint flags,
        out DataBlob dataOut);

    // metrics:allow-params OS 시그니처가 강제한다
    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CryptProtectData(
        ref DataBlob dataIn,
        nint description,
        ref DataBlob entropy,
        nint reserved,
        nint prompt,
        uint flags,
        out DataBlob dataOut);

    [LibraryImport("kernel32.dll")]
    internal static partial nint LocalFree(nint memory);

    [StructLayout(LayoutKind.Sequential)]
    internal struct DataBlob
    {
        public int Size;
        public nint Data;
    }
}
