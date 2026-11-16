using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>Windows 호출과 오류 코드만 전달한다. 대상 변경 호출에는 서비스 실행 잠금을 다시 건다.</summary>
public sealed class WindowsInjectionPort : IInjectionPort, IDisposable
{
    private const uint TargetAccess = 0x0002 | 0x0008 | 0x0010 | 0x0020 | 0x0400;
    private readonly OwnedKernelHandles _handles = new();

    /// <summary>중지 대기가 끝나도 진행 중인 네이티브 호출의 핸들을 먼저 닫지 않는다.</summary>
    public IDisposable RetainAttempt() => _handles.Retain();

    public IReadOnlyList<ProcessInfo> ListProcesses() => WindowsProcessCatalog.List();

    public ModuleList ReadModules(int processId) => WindowsProcessCatalog.ReadModules(processId);

    /// <summary>PROCESS_QUERY_LIMITED_INFORMATION으로만 열어 보호 수준을 읽는다(LDAP-004 BR-8).</summary>
    public ProtectionRead ReadProtection(int processId)
    {
        using var process = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryLimited, false, processId);
        if (process.IsInvalid)
        {
            return ProtectionRead.Unknown(Marshal.GetLastWin32Error());
        }

        return ProcessQueries.ReadProtection(process);
    }

    public PortResult OpenTarget(int processId)
    {
        if (!WindowsServiceHelpers.IsWindowsService())
        {
            return new PortResult(0, 5);
        }

        var handle = ProcessNativeMethods.OpenProcess(TargetAccess, false, processId);
        return Remember(handle);
    }

    public PortResult Allocate(long target, int byteCount)
    {
        var address = ProcessNativeMethods.VirtualAllocEx(_handles.Get<SafeProcessHandle>(target), 0, checked((nuint)byteCount), 0x3000, 0x04);
        return new PortResult(address, address == 0 ? Marshal.GetLastWin32Error() : 0);
    }

    public long? ReadCreationTime(long target) =>
        ProcessIdentityQueries.ReadCreationTime(_handles.Get<SafeProcessHandle>(target));

    public int WritePath(long target, long address, byte[] bytes)
    {
        var success = ProcessNativeMethods.WriteProcessMemory(_handles.Get<SafeProcessHandle>(target), (nint)address, bytes, (nuint)bytes.Length, out var written);
        return success ? written == (nuint)bytes.Length ? 0 : 299 : Marshal.GetLastWin32Error();
    }

    public PortResult GetLoadLibraryAddress()
    {
        // kernel32는 프로세스 시작 때부터 로드되어 있어 이 참조를 놓아도 주소가 유지된다.
        var module = NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "kernel32.dll"));
        try
        {
            return NativeLibrary.TryGetExport(module, "LoadLibraryW", out var address)
                ? new PortResult(address, 0) : new PortResult(0, 127);
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }

    public PortResult CreateThread(long target, long entry, long argument) => Remember(
        ProcessNativeMethods.CreateRemoteThread(_handles.Get<SafeProcessHandle>(target), 0, 0, (nint)entry, (nint)argument, 0, out _));

    public WaitResult WaitForThread(long thread, TimeSpan timeout)
    {
        var outcome = ProcessNativeMethods.WaitForSingleObject(_handles.Get<SafeWaitHandle>(thread), checked((uint)timeout.TotalMilliseconds));
        return outcome switch
        {
            0 => new WaitResult(WaitOutcome.Finished, 0),
            258 => new WaitResult(WaitOutcome.TimedOut, 0),
            _ => new WaitResult(WaitOutcome.Failed, Marshal.GetLastWin32Error()),
        };
    }

    public int Free(long target, long address) =>
        ProcessNativeMethods.VirtualFreeEx(_handles.Get<SafeProcessHandle>(target), (nint)address, 0, 0x8000) ? 0 : Marshal.GetLastWin32Error();

    public void Close(long handle) => _handles.Close(handle);

    public void Dispose() => _handles.Dispose();

    private PortResult Remember(SafeHandle handle)
    {
        var error = Marshal.GetLastWin32Error();
        if (!handle.IsInvalid)
        {
            return new PortResult(_handles.Add(handle), 0);
        }

        handle.Dispose();
        return new PortResult(0, error);
    }
}
