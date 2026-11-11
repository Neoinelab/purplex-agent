using System.Runtime.InteropServices;
using System.Security.AccessControl;
using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Native;

/// <summary>
/// 먼저 있던 객체를 믿어도 되는지 소유자와 DACL로 확인한다(BR-16, BR-46). 소유자가 허용 목록에 없거나 DACL이 프로필과 다르면 예외를 던진다.
/// 판정에 필요한 값은 핸들에서 직접 읽는다. 이름으로 다시 열면 그 사이에 객체가 바뀔 수 있기 때문이다.
/// </summary>
internal static class ObjectSecurityGuard
{
    private const int SeKernelObject = 6;
    private const uint OwnerAndDacl = 0x1 | 0x4;

    public static void Verify(nint handle, ChannelObjectTarget target, ChannelAccessPolicy policy)
    {
        var descriptor = Read(handle, target.Name);
        if (descriptor.Owner is null || !policy.AllowedOwners.Contains(descriptor.Owner))
        {
            throw ChannelOpenException.OwnerNotAllowed(target.Name);
        }

        if (ChannelAclComparer.Compare(descriptor, policy, target) is not null)
        {
            throw ChannelOpenException.AclMismatch(target.Name);
        }
    }

    private static RawSecurityDescriptor Read(nint handle, string name)
    {
        var status = ChannelNativeMethods.GetSecurityInfo(handle, SeKernelObject, OwnerAndDacl, out _, out _, out _, out _, out var descriptor);
        if (status != 0)
        {
            throw ChannelOpenException.OsFailure(name, (int)status);
        }

        try
        {
            var bytes = new byte[(int)ChannelNativeMethods.GetSecurityDescriptorLength(descriptor)];
            Marshal.Copy(descriptor, bytes, 0, bytes.Length);
            return new RawSecurityDescriptor(bytes, 0);
        }
        finally
        {
            ChannelNativeMethods.LocalFree(descriptor);
        }
    }
}
