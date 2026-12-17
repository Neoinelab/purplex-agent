using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Applying;

public sealed record GroupSidRefreshOptions
{
    public Purplex.Agent.Core.Hook.UserSidUpdates? UserSids { get; init; }

    public Purplex.Agent.Core.Hook.IUserSidRetryPublisher? UserSidPublisher { get; init; }
    public required GroupSidMemory Memory { get; init; }

    public required TimeProvider Clock { get; init; }

    public required IAgentLog Log { get; init; }

    /// <summary>지금 문서의 그룹을 모두 다시 조회하는 주기(설정 <c>SidRefreshIntervalSec</c>).</summary>
    public required TimeSpan Interval { get; init; }
}
