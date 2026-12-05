using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>서비스가 멈췄는지 확인한 결과. 멈추지 않았으면 데이터 정리를 건너뛴다.</summary>
internal sealed record ServiceStopResult(SetupStepResult Step, bool Stopped);

/// <summary>서비스 멈춤 확인 단계(INS-003 BR-15).</summary>
internal sealed class ServiceStopStep
{
    private readonly IAgentServiceProbe _service;
    private readonly TimeProvider _clock;

    public ServiceStopStep(IAgentServiceProbe service, TimeProvider clock)
    {
        _service = service;
        _clock = clock;
    }

    public async Task<ServiceStopResult> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var stopped = IsDown() || await HalfSecondPoll.UntilAsync(IsDown, _clock, cancellationToken).ConfigureAwait(false);
            var step = stopped
                ? SetupStepResult.Done(UninstallStepNames.ServiceStop)
                : SetupStepResult.Warning(UninstallStepNames.ServiceStop, "30초 안에 멈추지 않았습니다");
            return new ServiceStopResult(step, stopped);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return new ServiceStopResult(SetupStepResult.Warning(UninstallStepNames.ServiceStop, exception.GetType().Name), false);
        }
    }

    private bool IsDown() => _service.Read() != AgentServiceState.Active;
}
