using System.IO.Pipes;
using System.Security.AccessControl;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Native;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 프로필 권한의 이름 있는 파이프 인스턴스 하나를 바이트 모드, 읽기 방향으로 만들고 소유자와 DACL을 확인한다(LDAP-001 BR-45, BR-46).
/// 읽기 주체에게는 프로필이 정한 권한 값만 준다. LDAP 포트와 RPC 포트가 같은 코드를 쓴다.
/// </summary>
internal static class PipeInstanceFactory
{
    private const string PipePrefix = @"\\.\pipe\";

    public static NamedPipeServerStream Create(ChannelProfile profile, string fullName, int maxInstances)
    {
        var shortName = fullName.StartsWith(PipePrefix, StringComparison.OrdinalIgnoreCase) ? fullName[PipePrefix.Length..] : fullName;
        var stream = NamedPipeServerStreamAcl.Create(
            shortName, PipeDirection.In, maxInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, SecurityOf(profile.Access));
        try
        {
            Verify(stream, new ChannelObjectTarget(fullName, ChannelObjectKind.Pipe), profile.Access);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private static PipeSecurity SecurityOf(ChannelAccessPolicy access)
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in access.FullControl)
        {
            security.AddAccessRule(new PipeAccessRule(sid, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        foreach (var reader in access.Readers)
        {
            security.AddAccessRule(new PipeAccessRule(reader.Principal, (PipeAccessRights)reader.AccessFor(ChannelObjectKind.Pipe), AccessControlType.Allow));
        }

        return security;
    }

    private static void Verify(NamedPipeServerStream stream, ChannelObjectTarget target, ChannelAccessPolicy access)
    {
        var handle = stream.SafePipeHandle;
        var added = false;
        handle.DangerousAddRef(ref added);
        try
        {
            ObjectSecurityGuard.Verify(handle.DangerousGetHandle(), target, access);
        }
        finally
        {
            handle.DangerousRelease();
        }
    }
}
