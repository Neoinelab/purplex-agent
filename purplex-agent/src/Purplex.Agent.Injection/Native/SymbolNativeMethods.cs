using System.Runtime.InteropServices;

namespace Purplex.Agent.Injection.Native;

/// <summary>전체 경로로 불러온 DbgHelp에서만 바인딩하는 호출 규약.</summary>
internal static class SymbolNativeMethods
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool Initialize(nint process, string path, [MarshalAs(UnmanagedType.Bool)] bool invade);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint SetOptions(uint options);

    // metrics:allow-params SymLoadModuleExW의 OS 시그니처가 인자 8개다
    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode, SetLastError = true)]
    internal delegate ulong LoadImage(nint process, nint file, string image, string? module, ulong address, uint size, nint data, uint flags);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Ansi, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool FindName(nint process, string name, nint symbol);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool Cleanup(nint process);
}
