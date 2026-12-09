using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>끝난 주입 시도 하나. 예외로 끝났으면 <see cref="Result"/>가 없고 예외 형식 이름만 있다.</summary>
public sealed record RpcAttemptEnd(RpcProcess Process, long CreationTime, DateTimeOffset EndedAt)
{
    public AttemptResult? Result { get; init; }

    public string? ExceptionType { get; init; }

    /// <summary>대상이 lsass.exe인지. 죽으면 서버가 재부팅되므로 다시 시도하지 않는다.</summary>
    public bool Critical { get; init; }
}
