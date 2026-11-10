using System.Runtime.InteropServices;
using System.Security.Principal;
using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Native;

/// <summary>프로필 권한(상속을 끊은 DACL)으로 이름 있는 공유 메모리와 이벤트를 만든다. 같은 이름이 이미 있으면 그것을 열고 <see cref="CreatedObject.AlreadyExisted"/>를 켠다.</summary>
internal static class KernelObjectFactory
{
    private const uint PageReadWrite = 0x04;
    private const int ErrorAlreadyExists = 183;
    private const int InvalidHandleValue = -1;

    public static CreatedObject CreateMapping(string name, uint size, ChannelAccessPolicy access) =>
        Create(name, access, (ref ChannelNativeMethods.SecurityAttributes attributes) =>
            ChannelNativeMethods.CreateFileMappingW(new nint(InvalidHandleValue), ref attributes, PageReadWrite, 0, size, name));

    public static CreatedObject CreateAutoResetEvent(string name, ChannelAccessPolicy access) =>
        Create(name, access, (ref ChannelNativeMethods.SecurityAttributes attributes) =>
            ChannelNativeMethods.CreateEventW(ref attributes, manualReset: false, initialState: false, name));

    public static CreatedObject CreateManualResetEvent(string name, ChannelAccessPolicy access) =>
        Create(name, access, (ref ChannelNativeMethods.SecurityAttributes attributes) =>
            ChannelNativeMethods.CreateEventW(ref attributes, manualReset: true, initialState: false, name));

    /// <summary>NULL DACL을 피하려고 ACE마다 SID를 명시한 SDDL을 쓴다(NFR-04).</summary>
    public static string Sddl(ChannelAccessPolicy access) =>
        "D:P" + string.Concat(access.FullControl.Select(sid => $"(A;;GA;;;{sid.Value})"));

    private static CreatedObject Create(string name, ChannelAccessPolicy access, CreateCall create)
    {
        if (!ChannelNativeMethods.ConvertStringSecurityDescriptorToSecurityDescriptorW(Sddl(access), 1, out var descriptor, out _))
        {
            throw ChannelOpenException.OsFailure(name, Marshal.GetLastWin32Error());
        }

        try
        {
            var attributes = new ChannelNativeMethods.SecurityAttributes
            {
                Length = Marshal.SizeOf<ChannelNativeMethods.SecurityAttributes>(),
                Descriptor = descriptor,
                InheritHandle = 0,
            };
            var raw = create(ref attributes);
            var error = Marshal.GetLastWin32Error();
            if (raw == 0)
            {
                throw ChannelOpenException.OsFailure(name, error);
            }

            return new CreatedObject(new KernelObjectHandle(raw), error == ErrorAlreadyExists);
        }
        finally
        {
            ChannelNativeMethods.LocalFree(descriptor);
        }
    }

    private delegate nint CreateCall(ref ChannelNativeMethods.SecurityAttributes attributes);

    internal sealed record CreatedObject(KernelObjectHandle Handle, bool AlreadyExisted);
}
