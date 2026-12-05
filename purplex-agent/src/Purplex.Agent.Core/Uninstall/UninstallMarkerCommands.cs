using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary><c>uninstall prepare</c>와 <c>uninstall cancel</c>(INS-003 BR-5·BR-6). 결과는 한 줄이다.</summary>
internal sealed class UninstallMarkerCommands
{
    private const string CancelStep = "제거 표시 파일 지우기";
    private const int FailureCode = 1;

    private readonly SetupPaths _paths;
    private readonly UninstallDataPorts _data;

    public UninstallMarkerCommands(SetupPaths paths, UninstallDataPorts data)
    {
        _paths = paths;
        _data = data;
    }

    private string MarkerPath => Path.Combine(_paths.ProgramDataDirectory, UninstallFileNames.Marker);

    public UninstallOutcome Prepare()
    {
        try
        {
            var state = _data.Security.Inspect(_paths.ProgramDataDirectory);
            var refusal = state.Kind == SetupFolderKind.Missing ? "데이터 폴더가 없습니다" : SetupFolderRefusal.ReasonFor(state);
            if (refusal is not null)
            {
                return Finish(SetupStepResult.Failure(UninstallStepNames.Marker, refusal));
            }

            _data.Files.CreateIfAbsent(MarkerPath, []);
            return Finish(SetupStepResult.Done(UninstallStepNames.Marker));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return Finish(SetupStepResult.Failure(UninstallStepNames.Marker, exception.GetType().Name));
        }
    }

    public UninstallOutcome Cancel()
    {
        try
        {
            var kind = _data.Security.Inspect(MarkerPath).Kind;
            if (kind != SetupFolderKind.Missing)
            {
                DataEntryRemoval.Delete(_data.Entries, new DataEntry(MarkerPath, kind));
            }

            return Finish(SetupStepResult.Done(CancelStep));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return Finish(SetupStepResult.Failure(CancelStep, exception.GetType().Name));
        }
    }

    private static UninstallOutcome Finish(SetupStepResult result) =>
        new(result.Failed ? FailureCode : 0, result.Lines, []);
}
