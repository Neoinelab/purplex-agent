using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>프로세스에 올라간 DLL의 첫 페이지를 읽기 권한으로만 읽는다(LDAP-002 BR-100).</summary>
public sealed class WindowsLoadedImageReader : ILoadedImageReader
{
    private const int ModuleNotFound = 126;
    private const int PartialCopy = 299;
    private const int HeaderLength = 4096;

    private readonly string _moduleName;

    public WindowsLoadedImageReader(string moduleName)
    {
        _moduleName = moduleName;
    }

    public LoadedImageHeader ReadHeader(int processId)
    {
        using var process = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryAndRead, false, processId);
        if (process.IsInvalid)
        {
            return new LoadedImageHeader(null, Marshal.GetLastWin32Error());
        }

        var (modules, errorCode) = ProcessModuleNames.Handles(process, ProcessModuleNames.ListModules64Bit);
        if (modules is null)
        {
            return new LoadedImageHeader(null, errorCode);
        }

        // 모듈 핸들은 그 프로세스 안에서 DLL이 올라간 시작 주소다.
        var address = Array.Find(modules, module => string.Equals(ProcessModuleNames.NameOf(process, module), _moduleName, StringComparison.OrdinalIgnoreCase));
        return address == 0 ? new LoadedImageHeader(null, ModuleNotFound) : ReadFirstPage(process, address);
    }

    private static LoadedImageHeader ReadFirstPage(SafeProcessHandle process, nint address)
    {
        var bytes = new byte[HeaderLength];
        if (!ProcessNativeMethods.ReadProcessMemory(process, address, bytes, (nuint)bytes.Length, out var read))
        {
            return new LoadedImageHeader(null, Marshal.GetLastWin32Error());
        }

        return read == (nuint)bytes.Length ? new LoadedImageHeader(bytes, 0) : new LoadedImageHeader(null, PartialCopy);
    }
}
