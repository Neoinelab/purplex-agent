using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>RPC 미적용 항목의 재료(PORTAL-004 BR-36). 모두 그 순간의 메모리 값이라 만들 때 프로세스를 열지 않는다.</summary>
public sealed record RpcNotAppliedFacts
{
    public required RpcApplySnapshot Apply { get; init; }

    /// <summary>마지막 주입 조사. 없거나 실패한 조사면 아는 실패와 스스로 보고한 프로세스를 담는다(BR-39).</summary>
    public ProbeSnapshot? Probe { get; init; }

    /// <summary>정기 조사를 끈 설정인지. 끄면 다시 시도하지 않는다(BR-48).</summary>
    public bool ProbeOff { get; init; }

    public RpcAttemptSnapshot? Attempts { get; init; }

    /// <summary>규칙 통로가 준비되지 않았으면 그것을 처음 안 때, 준비됐으면 null.</summary>
    public DateTimeOffset? ChannelNotReadySince { get; init; }
}
