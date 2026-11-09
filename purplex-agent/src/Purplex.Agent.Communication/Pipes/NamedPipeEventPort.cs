using System.IO.Pipes;
using System.Security.AccessControl;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Native;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 프로필 권한의 이름 있는 파이프를 인스턴스 1개, 바이트 모드, 읽기 방향으로 만든다(BR-45).
/// 만든 뒤 소유자와 DACL을 확인하고 다르면 닫는다(BR-46). "첫 인스턴스만" 옵션은 코드에서 따로 지정하지 않는다.
/// 서버 쪽 핸들이 모두 닫히면 옛 클라이언트가 남아 있어도 새 인스턴스를 만들 수 있다(S-97에서 확인).
/// </summary>
public sealed class NamedPipeEventPort : IEventPipePort
{
    private const string PipePrefix = @"\\.\pipe\";

    private readonly ChannelProfile _profile;

    public NamedPipeEventPort(ChannelProfile profile)
    {
        _profile = profile;
    }

    public IEventPipeListener Create()
    {
        var fullName = _profile.Names.PipeName;
        var shortName = fullName.StartsWith(PipePrefix, StringComparison.OrdinalIgnoreCase) ? fullName[PipePrefix.Length..] : fullName;
        var stream = NamedPipeServerStreamAcl.Create(
            shortName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, SecurityOf(_profile.Access));
        var listener = new NamedPipeEventListener(stream);
        try
        {
            VerifyOwnerAndAcl(listener, fullName);
            return listener;
        }
        catch
        {
            listener.Dispose();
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

        return security;
    }

    private void VerifyOwnerAndAcl(NamedPipeEventListener listener, string name)
    {
        var handle = listener.Handle;
        var added = false;
        handle.DangerousAddRef(ref added);
        try
        {
            ObjectSecurityGuard.Verify(handle.DangerousGetHandle(), name, _profile.Access);
        }
        finally
        {
            handle.DangerousRelease();
        }
    }
}
