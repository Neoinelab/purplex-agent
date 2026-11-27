using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>토큰 파일 복호화에 쓰는 호출 선언. 복호화(CryptUnprotectData)만 있고 암호화 호출은 선언하지 않는다.</summary>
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

    [LibraryImport("kernel32.dll")]
    internal static partial nint LocalFree(nint memory);

    [StructLayout(LayoutKind.Sequential)]
    internal struct DataBlob
    {
        public int Size;
        public nint Data;
    }
}
