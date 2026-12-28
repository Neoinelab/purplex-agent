using System.Runtime.InteropServices;
using Purplex.Agent.Communication.Native;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Communication.Channels;

/// <summary>기존 객체의 소유자와 권한을 확인한 뒤 제거 신호를 끈 상태로 유지한다.</summary>
public sealed class ManualUnloadSignal : IUnloadSignal, IDisposable
{
    private readonly string _name;
    private readonly ChannelAccessPolicy _access;
    private KernelObjectHandle? _handle;

    public ManualUnloadSignal(string name, ChannelAccessPolicy access)
    {
        _name = name;
        _access = access;
    }

    public string? PrepareCleared()
    {
        try
        {
            using var candidate = new CandidateSignal(KernelObjectFactory.CreateManualResetEvent(_name, _access));
            if (candidate.Object.AlreadyExisted)
            {
                ObjectSecurityGuard.Verify(candidate.Object.Handle.DangerousGetHandle(), new ChannelObjectTarget(_name, ChannelObjectKind.Signal), _access);
            }

            if (!ChannelNativeMethods.ResetEvent(candidate.Object.Handle.DangerousGetHandle()))
            {
                throw ChannelOpenException.OsFailure(_name, Marshal.GetLastWin32Error());
            }

            _handle?.Dispose();
            _handle = candidate.Take();
            return null;
        }
        catch (ChannelOpenException exception)
        {
            return exception.Message;
        }
    }

    public bool IsSignaled() =>
        _handle is not { } handle || ChannelNativeMethods.WaitForSingleObject(handle.DangerousGetHandle(), 0) != ChannelNativeMethods.WaitTimeout;

    public void Dispose() => _handle?.Dispose();

    private sealed class CandidateSignal(KernelObjectFactory.CreatedObject created) : IDisposable
    {
        private bool _transferred;

        public KernelObjectFactory.CreatedObject Object { get; } = created;

        public KernelObjectHandle Take()
        {
            _transferred = true;
            return Object.Handle;
        }

        public void Dispose()
        {
            if (!_transferred)
            {
                Object.Handle.Dispose();
            }
        }
    }
}
