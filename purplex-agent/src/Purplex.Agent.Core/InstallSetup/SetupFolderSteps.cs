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
            var refusal = Refusal(state);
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

    // 다른 곳을 가리키는 폴더나 낯선 소유자의 폴더에는 권한도 파일도 쓰지 않는다.
    private static string? Refusal(SetupFolderState state)
    {
        if (state.Kind == SetupFolderKind.ReparsePoint)
        {
            return "연결 지점입니다";
        }

        if (state.Kind == SetupFolderKind.File)
        {
            return "폴더가 아니라 파일입니다";
        }

        var knownOwner = state.Owner is SetupOwner.System or SetupOwner.Administrators;
        return state.Kind == SetupFolderKind.Directory && !knownOwner ? "소유자가 SYSTEM이나 Administrators가 아닙니다" : null;
    }
}
