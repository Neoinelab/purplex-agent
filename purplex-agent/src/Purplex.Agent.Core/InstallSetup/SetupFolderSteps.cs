namespace Purplex.Agent.Core.InstallSetup;

/// <summary>데이터 폴더와 심볼 캐시 폴더 단계(BR-27~BR-29, BR-35~BR-37). 두 폴더가 같은 권한 값을 쓴다.</summary>
internal sealed class SetupFolderSteps
{
    private readonly SetupPaths _paths;
    private readonly ISetupSecurity _security;

    public SetupFolderSteps(SetupPaths paths, ISetupSecurity security)
    {
        _paths = paths;
        _security = security;
    }

    public SetupStepResult DataFolder()
    {
        try
        {
            var state = _security.Inspect(_paths.ProgramDataDirectory);
            var refusal = SetupFolderRefusal.ReasonFor(state);
            if (refusal is not null)
            {
                return SetupStepResult.Failure(SetupStepNames.DataFolder, refusal);
            }

            _security.Apply(SetupAclRequests.ForFolder(_paths.ProgramDataDirectory, state.Kind == SetupFolderKind.Missing));
            return SetupStepResult.Done(SetupStepNames.DataFolder);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Failure(SetupStepNames.DataFolder, exception.Message);
        }
    }

    public SetupStepResult SymbolCache()
    {
        try
        {
            var state = _security.Inspect(_paths.SymbolCacheDirectory);
            if (state.Kind is SetupFolderKind.File or SetupFolderKind.ReparsePoint)
            {
                var reason = state.Kind == SetupFolderKind.File ? "파일입니다" : "연결 지점입니다";
                return SetupStepResult.Warning(SetupStepNames.SymbolCache, reason);
            }

            _security.Apply(SetupAclRequests.ForFolder(_paths.SymbolCacheDirectory, state.Kind == SetupFolderKind.Missing));
            return SetupStepResult.Done(SetupStepNames.SymbolCache);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Warning(SetupStepNames.SymbolCache, exception.Message);
        }
    }
}
