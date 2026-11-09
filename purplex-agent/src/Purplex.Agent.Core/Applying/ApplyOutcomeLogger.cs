using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Applying;

/// <summary>처리 결과에 되돌리지 못한 일이 있으면 일 하나당 경고 한 줄을 남긴다(LDAP-002 BR-69). 보고 처리와 시간 초과 처리가 같이 쓴다.</summary>
public sealed class ApplyOutcomeLogger
{
    private readonly IAgentLog _log;

    public ApplyOutcomeLogger(IAgentLog log)
    {
        _log = log;
    }

    public void Log(ApplyOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        foreach (var note in outcome.Notes)
        {
            _log.Warning($"규칙 되돌리기를 끝내지 못했습니다: {note}");
        }
    }
}
