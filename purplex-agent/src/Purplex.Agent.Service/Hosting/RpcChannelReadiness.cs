using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Service.Hosting;

/// <summary>주입 전에 문서 쓰기와 첫 파이프 만들기의 성공을 함께 확인한다.</summary>
public sealed class RpcChannelReadiness : IRpcInjectionReadiness
{
    private readonly RpcApplyTracker _tracker;
    private readonly RpcPipeServers _pipes;

    public RpcChannelReadiness(RpcApplyTracker tracker, RpcPipeServers pipes)
    {
        _tracker = tracker;
        _pipes = pipes;
    }

    public bool IsReady => _tracker.Current is not null && _pipes.HasCreated;
}
