using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 정리 단계(INS-003 BR-33~BR-35).</summary>
internal sealed class DataCleanupStep
{
    private readonly SetupPaths _paths;
    private readonly UninstallDataPorts _data;

    public DataCleanupStep(SetupPaths paths, UninstallDataPorts data)
    {
        _paths = paths;
        _data = data;
    }

    private string Root => _paths.ProgramDataDirectory;

    public SetupStepResult Run(bool keepsData)
    {
        var state = _data.Security.Inspect(Root);
        if (state.Kind == SetupFolderKind.Missing)
        {
            return SetupStepResult.Done(UninstallStepNames.Data, "데이터 폴더가 없습니다");
        }

        if (SetupFolderRefusal.ReasonFor(state) is { } refusal)
        {
            return SetupStepResult.Warning(UninstallStepNames.Data, refusal);
        }

        return keepsData ? RemoveMarkerOnly() : RemoveAll();
    }

    private SetupStepResult RemoveMarkerOnly()
    {
        var path = Path.Combine(Root, UninstallFileNames.Marker);
        try
        {
            var kind = _data.Security.Inspect(path).Kind;
            if (kind != SetupFolderKind.Missing)
            {
                DataEntryRemoval.Delete(_data.Entries, new DataEntry(path, kind));
            }

            return SetupStepResult.Done(UninstallStepNames.Data, "KEEP_DATA=1이라 제거 표시 파일만 지웁니다");
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return Failed([$"지우지 못함: {UninstallFileNames.Marker} ({exception.GetType().Name})"]);
        }
    }

    private SetupStepResult RemoveAll()
    {
        var report = new DataFolderSweep(_data.Entries, Root, new HashSet<string>()).Run();
        return report.Failures.Count == 0
            ? SetupStepResult.Done(UninstallStepNames.Data, $"지운 항목 {report.Deleted}개")
            : Failed(report.Failures);
    }

    private static SetupStepResult Failed(IReadOnlyList<string> failures)
    {
        var summary = SetupStepResult.Warning(UninstallStepNames.Data, $"지우지 못한 항목 {failures.Count}개");
        return SetupStepResult.Passthrough([.. summary.Lines, .. failures]);
    }
}
