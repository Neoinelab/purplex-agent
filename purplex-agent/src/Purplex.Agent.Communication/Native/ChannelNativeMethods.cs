using System.Runtime.InteropServices;

namespace Purplex.Agent.Communication.Native;

/// <summary>공유 메모리·이벤트·보안 설명자에 쓰는 Windows 호출의 선언. P/Invoke는 이 파일에만 둔다.</summary>
internal static partial class ChannelNativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SecurityAttributes
    {
        public int Length;
        public nint Descriptor;
        public int InheritHandle;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryBasicInformation
    {
        public nint BaseAddress;
        public nint AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    // metrics:allow-params CreateFileMappingW의 OS 시그니처가 인자 6개다
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateFileMappingW(nint file, ref SecurityAttributes attributes, uint protect, uint sizeHigh, uint sizeLow, string name);

    // metrics:allow-params CreateEventW의 OS 시그니처가 인자 4개다
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateEventW(ref SecurityAttributes attributes, [MarshalAs(UnmanagedType.Bool)] bool manualReset, [MarshalAs(UnmanagedType.Bool)] bool initialState, string name);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint OpenEventW(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, string name);

    // metrics:allow-params MapViewOfFile의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint MapViewOfFile(nint mapping, uint access, uint offsetHigh, uint offsetLow, nuint bytes);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnmapViewOfFile(nint address);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetEvent(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ResetEvent(nint handle);

    internal const uint WaitTimeout = 0x102;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nuint VirtualQuery(nint address, out MemoryBasicInformation information, nuint length);

    [LibraryImport("kernel32.dll")]
    internal static partial nint LocalFree(nint memory);

    // metrics:allow-params ConvertStringSecurityDescriptorToSecurityDescriptorW의 OS 시그니처가 인자 4개다
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string sddl, uint revision, out nint descriptor, out uint size);

    // metrics:allow-params GetSecurityInfo의 OS 시그니처가 인자 8개다
    [LibraryImport("advapi32.dll")]
    internal static partial uint GetSecurityInfo(nint handle, int objectType, uint information, out nint owner, out nint group, out nint dacl, out nint sacl, out nint descriptor);

    [LibraryImport("advapi32.dll")]
    internal static partial uint GetSecurityDescriptorLength(nint descriptor);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetNamedPipeClientProcessId(SafeHandle pipe, out uint clientProcessId);
}
