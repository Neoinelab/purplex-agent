using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Hosting;

/// <summary>시작 경로의 1단계: 안전 잠금(BR-1). 판단은 Core의 <see cref="StartGate"/>가 하고 여기서는 결과를 로그와 상태 사유로 남긴다.</summary>
public sealed class LdapStartGuard
{
    private readonly StartGate _gate = new();
    private readonly ExecutionEnvironment _environment;
    private readonly AgentSettings _settings;
    private readonly PathServices _services;

    public LdapStartGuard(ExecutionEnvironment environment, AgentSettings settings, PathServices services)
    {
        _environment = environment;
        _settings = settings;
        _services = services;
    }

    public bool Allows()
    {
        var decision = _gate.Decide(new StartInputs(_environment.IsService, _settings.ProtectionMode, _environment.AccountName));
        if (decision.InfoLog is not null)
        {
            _services.Log.Information(decision.InfoLog);
        }

        if (decision.StatusReason is not null)
        {
            _services.Reasons.Set(StatusReasonSlot.Injection, decision.StatusReason);
        }

        return decision.ShouldStart;
    }
}
