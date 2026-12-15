using System.Runtime.InteropServices;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Native;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Communication.SharedMemory;

/// <summary>
/// 규칙 공유 메모리와 변경 알림을 프로필대로 열고 문서를 쓴다. 먼저 있던 객체는 소유자, DACL, 크기를 확인한 뒤에만 쓴다(BR-16).
/// 이 클래스가 직접 만든 객체는 소유자 확인을 하지 않는다. 자기 토큰이 소유자이기 때문이다.
/// </summary>
public sealed class SharedRuleWriter : ISharedRuleWriter, IHookDebugTarget, IDisposable
{
    private const uint FileMapWrite = 0x0002;

    private readonly MappedRuleWindow _window;
    private readonly KernelObjectHandle _memory;
    private readonly KernelObjectHandle _signal;
    private readonly SharedRuleDocumentWriter _writer;

    private SharedRuleWriter(OpenedObjects opened, SharedRuleSlotSettings settings)
    {
        _memory = opened.Memory;
        _signal = opened.Signal;
        _window = opened.Window;
        _writer = new SharedRuleDocumentWriter(_window, new EventRuleSignal(_signal), settings);
    }

    public SafeHandle MemoryHandle => _memory;

    public SafeHandle SignalHandle => _signal;

    /// <summary>객체를 쓸 수 없으면 <see cref="ChannelOpenException"/>. 이미 만든 객체는 닫는다.</summary>
    public static SharedRuleWriter Open(ChannelProfile profile, SharedRuleSlotSettings settings)
    {
        var names = profile.Names;
        var memory = KernelObjectFactory.CreateMapping(names.MemoryName, SharedRuleLayout.TotalSize, profile.Access);
        KernelObjectHandle? signal = null;
        MappedRuleWindow? window = null;
        try
        {
            VerifyIfPreExisting(memory, new ChannelObjectTarget(names.MemoryName, ChannelObjectKind.Memory), profile.Access);
            window = MapWindow(memory, names.MemoryName);
            var created = KernelObjectFactory.CreateAutoResetEvent(names.ChangeSignalName, profile.Access);
            signal = created.Handle;
            VerifyIfPreExisting(created, new ChannelObjectTarget(names.ChangeSignalName, ChannelObjectKind.Signal), profile.Access);
            return new SharedRuleWriter(new OpenedObjects(memory.Handle, signal, window), settings);
        }
        catch
        {
            window?.Dispose();
            signal?.Dispose();
            memory.Handle.Dispose();
            throw;
        }
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document) => _writer.Write(document);

    public void PublishDebugFlag() => _writer.PublishDebugFlag();

    public void Dispose()
    {
        _window.Dispose();
        _signal.Dispose();
        _memory.Dispose();
    }

    private static void VerifyIfPreExisting(KernelObjectFactory.CreatedObject created, ChannelObjectTarget target, ChannelAccessPolicy policy)
    {
        if (!created.AlreadyExisted)
        {
            return;
        }

        var added = false;
        created.Handle.DangerousAddRef(ref added);
        try
        {
            ObjectSecurityGuard.Verify(created.Handle.DangerousGetHandle(), target, policy);
        }
        finally
        {
            created.Handle.DangerousRelease();
        }
    }

    private static MappedRuleWindow MapWindow(KernelObjectFactory.CreatedObject memory, string name)
    {
        var mapping = memory.Handle;
        var added = false;
        mapping.DangerousAddRef(ref added);
        try
        {
            var address = ChannelNativeMethods.MapViewOfFile(mapping.DangerousGetHandle(), FileMapWrite, 0, 0, 0);
            if (address == 0)
            {
                throw ChannelOpenException.OsFailure(name, Marshal.GetLastWin32Error());
            }

            var view = new MappedViewHandle(address, SharedRuleLayout.TotalSize);
            if (memory.AlreadyExisted && MappedSize(address) < SharedRuleLayout.TotalSize)
            {
                view.Dispose();
                throw ChannelOpenException.TooSmall(name);
            }

            return new MappedRuleWindow(name, view);
        }
        finally
        {
            mapping.DangerousRelease();
        }
    }

    /// <summary>OS는 매핑 크기를 페이지 단위로 올려서 알려 준다. 그래서 4096바이트처럼 한참 작은 객체는 걸러지지만 1페이지 안쪽의 차이는 보지 못한다.</summary>
    private static ulong MappedSize(nint address) =>
        ChannelNativeMethods.VirtualQuery(address, out var information, (nuint)Marshal.SizeOf<ChannelNativeMethods.MemoryBasicInformation>()) == 0
            ? 0
            : information.RegionSize;

    private sealed record OpenedObjects(KernelObjectHandle Memory, KernelObjectHandle Signal, MappedRuleWindow Window);
}
