namespace Purplex.Agent.Core.InstallSetup;

/// <summary>이전 입력값 읽기, 서비스 환경 값, 설치 입력값 저장 단계(INS-003 BR-41~BR-47).</summary>
internal sealed class SetupRegistrySteps
{
    private readonly IInstallSettingsStore _settings;
    private readonly IServiceEnvironment _environment;

    public SetupRegistrySteps(IInstallSettingsStore settings, IServiceEnvironment environment)
    {
        _settings = settings;
        _environment = environment;
    }

    /// <summary>읽지 못하면 기억한 값이 없는 것처럼 계속하고 경고 줄을 함께 돌려준다.</summary>
    public (IReadOnlyDictionary<string, string> Values, SetupStepResult? Warning) ReadPrevious()
    {
        try
        {
            return (_settings.Read(), null);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return (new Dictionary<string, string>(), SetupStepResult.Warning(SetupStepNames.PreviousInput, exception.GetType().Name));
        }
    }

    // 환경 값이 없으면 운영 서버에서 Local 프로필로 돌 수 있어 필수 단계다.
    public SetupStepResult ServiceEnvironment(SetupOptions options)
    {
        try
        {
            _environment.Replace([$"{Settings.AgentProfileParser.VariableName}={options.AgentProfile}"]);
            return SetupStepResult.Done(SetupStepNames.ServiceEnvironment);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Failure(SetupStepNames.ServiceEnvironment, exception.Message);
        }
    }

    public SetupStepResult SaveInputs(IReadOnlyList<StoredInputChange> changes)
    {
        try
        {
            foreach (var change in changes)
            {
                if (change.Value is { } value)
                {
                    _settings.Write(change.Name, value);
                }
                else
                {
                    _settings.Delete(change.Name);
                }
            }

            return SetupStepResult.Done(SetupStepNames.SaveInputs);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Warning(SetupStepNames.SaveInputs, exception.GetType().Name);
        }
    }
}
