using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Rules;

public sealed record RuleChangeOptions
{
    public required TimeProvider Clock { get; init; }

    public required StatusReasons Reasons { get; init; }

    public required IAgentLog Log { get; init; }

    /// <summary>적용 추적기의 되돌림과 같은 객체를 공유해야 하므로 호출자가 넘긴다.</summary>
    public RuleFileBaseline Baseline { get; init; } = new();

    /// <summary>적용에 성공하면 지울 "규칙 파일 깨짐" 사유 자리. LDAP과 RPC가 서로의 사유를 지우지 않도록 파일마다 다르다.</summary>
    public StatusReasonSlot InvalidSlot { get; init; } = StatusReasonSlot.RulesFileInvalid;
}
