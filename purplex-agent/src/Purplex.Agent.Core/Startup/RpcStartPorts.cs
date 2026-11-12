namespace Purplex.Agent.Core.Startup;

/// <summary>RPC 파이프 서버를 시작하고 멈추는 포트(RPC-004 BR-10). 시작 때 던진 예외는 시작 경로 바깥 경계(BR-18)가 잡는다.</summary>
public interface IRpcPipeStarter
{
    Task OpenServersAsync(CancellationToken cancellationToken);

    Task CloseServersAsync();
}

/// <summary>LDAP·RPC가 함께 쓰는 consumer를 한 번만 시작하고 멈추는 포트(RPC-004 BR-11, BR-22).</summary>
public interface ISharedConsumer
{
    /// <summary>두 시작 경로가 모두 부르므로 여러 번 불러도 한 번만 시작한다.</summary>
    void StartOnce();

    Task StopAsync();
}
