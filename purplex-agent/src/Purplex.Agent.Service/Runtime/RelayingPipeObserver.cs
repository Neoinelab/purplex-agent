using Purplex.Agent.Communication.Pipes;

namespace Purplex.Agent.Service.Runtime;

/// <summary>파이프 관찰자를 감싸 LDAP DLL 연결 변화를 배포 처리에도 알린다(PORTAL-002 BR-13). 줄 처리는 그대로 맡긴다.</summary>
public sealed class RelayingPipeObserver : IPipeServerObserver
{
    private readonly PipeEventObserver _inner;
    private readonly ApplyOutcomeRelay _relay;

    public RelayingPipeObserver(PipeEventObserver inner, ApplyOutcomeRelay relay)
    {
        _inner = inner;
        _relay = relay;
    }

    public void LineReceived(ReadOnlyMemory<byte> line) => _inner.LineReceived(line);

    public void ConnectionChanged(bool connected)
    {
        // 추적기가 먼저 연결 상태를 알아야 기다리던 배포가 깨어났을 때 시간 확인이 올바르다.
        _inner.ConnectionChanged(connected);
        _relay.ConnectionChanged(connected);
    }
}
