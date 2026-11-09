using System.Runtime.InteropServices;
using System.Security.AccessControl;

namespace Purplex.Agent.Integration.Tests.Support;

/// <summary>제품 코드와 따로 객체를 만들고 권한을 읽는 시험용 Windows 호출. 제품 어댑터의 결과를 독립적으로 확인하려고 쓴다.</summary>
internal static partial class KernelNative
{
    private const uint PageReadWrite = 0x04;
    private const int SeKernelObject = 6;
    private const uint OwnerAndDacl = 0x1 | 0x4;
    private const int InvalidHandleValue = -1;

    /// <summary>SDDL 글자로 정한 권한으로 이름 있는 공유 메모리를 만든다. 핸들을 돌려주며 호출자가 닫는다.</summary>
    public static nint CreateMappingWithSddl(string name, uint size, string sddl)
    {
        if (ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, 1, out var descriptor, out _) == 0)
        {
            throw new InvalidOperationException($"SDDL 변환 실패 (오류 {Marshal.GetLastWin32Error()})");
        }

        try
        {
            var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = descriptor, InheritHandle = 0 };
            var handle = CreateFileMappingW(new nint(InvalidHandleValue), ref attributes, PageReadWrite, 0, size, name);
            if (handle == 0)
            {
                throw new InvalidOperationException($"공유 메모리 만들기 실패 (오류 {Marshal.GetLastWin32Error()})");
            }

            return handle;
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    public static void Close(nint handle) => CloseHandle(handle);

    /// <summary>커널 객체 핸들의 소유자와 DACL을 읽는다. 핸들에 READ_CONTROL이 있어야 한다.</summary>
    public static RawSecurityDescriptor ReadSecurity(nint handle)
    {
        var status = GetSecurityInfo(handle, SeKernelObject, OwnerAndDacl, out _, out _, out _, out _, out var descriptor);
        if (status != 0)
        {
            throw new InvalidOperationException($"보안 설명자 읽기 실패 (오류 {status})");
        }

        try
        {
            var length = (int)GetSecurityDescriptorLength(descriptor);
            var bytes = new byte[length];
            Marshal.Copy(descriptor, bytes, 0, length);
            return new RawSecurityDescriptor(bytes, 0);
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Length;
        public nint Descriptor;
        public int InheritHandle;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFileMappingW(nint file, ref SecurityAttributes attributes, uint protect, uint sizeHigh, uint sizeLow, string name);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int ConvertStringSecurityDescriptorToSecurityDescriptorW(string sddl, uint revision, out nint descriptor, out uint size);

    [LibraryImport("advapi32.dll")]
    private static partial uint GetSecurityInfo(nint handle, int objectType, uint information, out nint owner, out nint group, out nint dacl, out nint sacl, out nint descriptor);

    [LibraryImport("advapi32.dll")]
    private static partial uint GetSecurityDescriptorLength(nint descriptor);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint LocalFree(nint memory);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
