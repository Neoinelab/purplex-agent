using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Injection.Native;

internal static partial class ProcessNativeMethods
{
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    // metrics:allow-params QueryFullProcessImageNameW의 OS 시그니처가 인자 4개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, char* name, ref uint length);

    // metrics:allow-params VirtualAllocEx의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint VirtualAllocEx(SafeProcessHandle process, nint address, nuint size, uint allocation, uint protection);

    // metrics:allow-params WriteProcessMemory의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool WriteProcessMemory(SafeProcessHandle process, nint address, byte[] bytes, nuint size, out nuint written);

    // metrics:allow-params ReadProcessMemory의 OS 시그니처가 인자 5개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] bytes, nuint size, out nuint read);

    // metrics:allow-params VirtualFreeEx의 OS 시그니처가 인자 4개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool VirtualFreeEx(SafeProcessHandle process, nint address, nuint size, uint release);

    // metrics:allow-params CreateRemoteThread의 OS 시그니처가 인자 7개다
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeWaitHandle CreateRemoteThread(SafeProcessHandle process, nint attributes, nuint stackSize, nint entry, nint argument, uint flags, out uint id);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
}
