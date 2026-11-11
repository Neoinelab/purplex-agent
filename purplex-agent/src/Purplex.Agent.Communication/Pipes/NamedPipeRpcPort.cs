using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>RPC 이벤트 파이프 인스턴스를 만든다. 확인 방법은 LDAP 파이프와 같고 최대 인스턴스 수만 다르다(RPC-001 BR-29).</summary>
public sealed class NamedPipeRpcPort : IRpcPipePort
{
    private readonly ChannelProfile _profile;

    public NamedPipeRpcPort(ChannelProfile profile)
    {
        _profile = profile;
    }

    public IRpcPipeListener Create(string pipeName, int maxInstances) =>
        new NamedPipeRpcListener(PipeInstanceFactory.Create(_profile, pipeName, maxInstances));
}
