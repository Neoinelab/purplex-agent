using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// LDAP 이벤트 파이프를 인스턴스 1개로 만든다(BR-45). 만든 뒤 소유자와 DACL을 확인하고 다르면 닫는다(BR-46).
/// "첫 인스턴스만" 옵션은 코드에서 따로 지정하지 않는다. 서버 쪽 핸들이 모두 닫히면 옛 클라이언트가 남아 있어도 새 인스턴스를 만들 수 있다(S-97에서 확인).
/// </summary>
public sealed class NamedPipeEventPort : IEventPipePort
{
    private readonly ChannelProfile _profile;

    public NamedPipeEventPort(ChannelProfile profile)
    {
        _profile = profile;
    }

    public IEventPipeListener Create() =>
        new NamedPipeEventListener(PipeInstanceFactory.Create(_profile, _profile.Names.PipeName, 1));
}
