using System.Runtime.InteropServices;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Tests;

public sealed class NativeHandleLifetimeTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-57")]
    public void Dispose_PendingNativeAttempt_KeepsHandlesUntilAttemptEnds()
    {
        using var handles = new OwnedKernelHandles();
        var lifetime = handles.Retain();
        var handle = new TrackedHandle();
        var value = handles.Add(handle);

        handles.Dispose();

        Assert.False(handle.IsClosed);
        Assert.Same(handle, handles.Get<TrackedHandle>(value));
        lifetime.Dispose();
        Assert.True(handle.IsClosed);
        Assert.Equal(1, handle.ReleaseCalls);
        Assert.Throws<ObjectDisposedException>(() => handles.Retain());
    }

    private sealed class TrackedHandle : SafeHandle
    {
        public TrackedHandle() : base(0, true)
        {
            SetHandle(42);
        }

        public int ReleaseCalls { get; private set; }

        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle()
        {
            ReleaseCalls++;
            return true;
        }
    }
}
