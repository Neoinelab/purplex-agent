using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Symbols;

/// <summary>생성부터 정리까지 같은 작업 스레드에서만 DbgHelp를 부른다.</summary>
internal sealed class WindowsSymbolSession : ISymbolSession
{
    private readonly EventWaitHandle? _key;
    private readonly LibraryModule? _debug;
    private readonly LibraryModule? _server;
    private readonly SymbolNativeMethods.Cleanup? _cleanup;
    private readonly SymbolNativeMethods.FindName? _find;
    private readonly SymbolNativeMethods.SetOptions? _options;
    private readonly ulong _imageBase;
    private readonly uint _previousOptions;
    private readonly bool _initialized;
    private bool _disposed;
    private readonly IAgentLog _log;

    public WindowsSymbolSession(SymbolSessionRequest request, string serverPath, IAgentLog log)
    {
        _log = log;
        try
        {
            if (!File.Exists(serverPath))
            {
                log.Warning($"symsrv.dll이 없어 심볼을 조회할 수 없습니다 ({serverPath})");
                return;
            }

            var debuggerPath = Path.Combine(Path.GetDirectoryName(serverPath)!, "dbghelp.dll");
            if (!File.Exists(debuggerPath))
            {
                log.Warning($"dbghelp.dll이 없어 심볼을 조회할 수 없습니다 ({debuggerPath})");
                return;
            }

            _key = new EventWaitHandle(false, EventResetMode.AutoReset);
            _server = new LibraryModule(serverPath);
            _debug = new LibraryModule(debuggerPath);
            _options = _debug.Bind<SymbolNativeMethods.SetOptions>("SymSetOptions");
            _previousOptions = _options(0x00000400 | 0x00000200 | 0x00080000 | 0x00000004);
            _cleanup = _debug.Bind<SymbolNativeMethods.Cleanup>("SymCleanup");
            _find = _debug.Bind<SymbolNativeMethods.FindName>("SymFromName");
            var initialize = _debug.Bind<SymbolNativeMethods.Initialize>("SymInitializeW");
            _initialized = initialize(Key, request.SearchPath, false);
            if (!_initialized) { log.Warning($"심볼 세션 초기화 실패 (오류 {Marshal.GetLastWin32Error()})"); }
            if (_initialized)
            {
                var load = _debug.Bind<SymbolNativeMethods.LoadImage>("SymLoadModuleExW");
                _imageBase = load(Key, 0, request.ImagePath, null, 0, 0, 0, 0);
                if (_imageBase == 0) { log.Warning($"심볼 이미지 열기 실패 (오류 {Marshal.GetLastWin32Error()})"); }
            }
        }
        catch
        {
            ReleaseNativeResources();
            throw;
        }
    }

    private nint Key => _key!.SafeWaitHandle.DangerousGetHandle();

    public unsafe uint? Find(string decoratedName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_imageBase == 0 || _find is null)
        {
            return null;
        }

        // SYMBOL_INFO는 x64에서 88바이트다. 이름은 끝의 가변 길이 영역에 담긴다.
        Span<byte> buffer = stackalloc byte[88 + 2048];
        buffer.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, 88);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[80..], 2048);
        fixed (byte* pointer = buffer)
        {
            if (!_find(Key, decoratedName, (nint)pointer))
            {
                _log.Warning($"심볼 이름을 찾지 못했습니다 ({decoratedName}, 오류 {Marshal.GetLastWin32Error()})");
                return null;
            }
        }

        var address = BinaryPrimitives.ReadUInt64LittleEndian(buffer[56..]);
        var module = BinaryPrimitives.ReadUInt64LittleEndian(buffer[32..]);
        return module == _imageBase && address > module && address - module <= uint.MaxValue
            ? (uint)(address - module) : null;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            try
            {
                ReleaseNativeResources();
            }
            finally
            {
                WindowsSymbolSource.EndSession();
            }
        }
    }

    private void ReleaseNativeResources()
    {
        if (_initialized)
        {
            _cleanup?.Invoke(Key);
        }

        _options?.Invoke(_previousOptions);
        _debug?.Dispose();
        _server?.Dispose();
        _key?.Dispose();
    }
}
