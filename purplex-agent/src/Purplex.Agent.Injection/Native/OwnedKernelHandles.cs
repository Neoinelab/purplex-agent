using System.Runtime.InteropServices;

namespace Purplex.Agent.Injection.Native;

/// <summary>포트의 정수 핸들에 대응하는 소유권을 보관한다.</summary>
internal sealed class OwnedKernelHandles : IDisposable
{
    private readonly Dictionary<long, SafeHandle> _handles = [];
    private readonly object _gate = new();
    private int _users;
    private bool _disposeRequested;

    public IDisposable Retain()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposeRequested, this);
            _users++;
            return new Lifetime(this);
        }
    }

    public long Add(SafeHandle handle)
    {
        var value = handle.DangerousGetHandle().ToInt64();
        lock (_gate)
        {
            if (_disposeRequested && _users == 0)
            {
                handle.Dispose();
                throw new ObjectDisposedException(nameof(OwnedKernelHandles));
            }

            _handles.Add(value, handle);
        }

        return value;
    }

    public void Close(long value)
    {
        lock (_gate)
        {
            if (_handles.Remove(value, out var handle))
            {
                handle.Dispose();
            }
        }
    }

    public T Get<T>(long value) where T : SafeHandle
    {
        lock (_gate)
        {
            return (T)_handles[value];
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposeRequested = true;
            ReleaseIfUnused();
        }
    }

    private void ReleaseUser()
    {
        lock (_gate)
        {
            _users--;
            ReleaseIfUnused();
        }
    }

    private void ReleaseIfUnused()
    {
        if (!_disposeRequested || _users != 0)
        {
            return;
        }

        foreach (var handle in _handles.Values)
        {
            handle.Dispose();
        }

        _handles.Clear();
    }

    private sealed class Lifetime(OwnedKernelHandles owner) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.ReleaseUser();
            }
        }
    }
}
