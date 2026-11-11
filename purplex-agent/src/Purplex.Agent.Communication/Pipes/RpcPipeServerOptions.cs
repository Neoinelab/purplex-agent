using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>RPC 파이프 서버 여러 개를 돌리는 데 필요한 값.</summary>
public sealed record RpcPipeServerOptions
{
    public required ChannelProfile Profile { get; init; }

    public required int MaxInstances { get; init; }

    public required TimeProvider Clock { get; init; }

    public required IAgentLog Log { get; init; }
}
