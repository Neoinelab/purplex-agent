using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 정리 단계(INS-003 BR-33~BR-35).</summary>
internal sealed class DataCleanupStep
{
    private readonly SetupPaths _paths;
    private readonly UninstallDataPorts _data;
    private readonly IInstallSettingsStore _settings;

    public DataCleanupStep(SetupPaths paths, UninstallDataPorts data, IInstallSettingsStore settings)
    {
        _paths = paths;
        _data = data;
        _settings = settings;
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

    // 기억한 값을 읽지 못하면 예외를 그대로 올려 아무것도 지우지 않는다. 고객의 인증서 폴더를 모른 채 지우지 않기 위해서다.
    private SetupStepResult RemoveAll()
    {
        var plan = CertificateKeepPlan.For(Root, _settings.Read().GetValueOrDefault(SetupPropertyNames.TlsCertDir));
        if (plan.SkipReason is { } reason)
        {
            return SetupStepResult.Warning(UninstallStepNames.Data, reason);
        }

        var report = new DataFolderSweep(_data.Entries, Root, plan.Folders).Run();
        var summary = report.Failures.Count == 0
            ? SetupStepResult.Done(UninstallStepNames.Data, $"지운 항목 {report.Deleted}개")
            : Failed(report.Failures);
        return SetupStepResult.Passthrough([.. summary.Lines, .. report.Kept.Select(path => $"남김: {path}")]);
    }

    private static SetupStepResult Failed(IReadOnlyList<string> failures)
    {
        var summary = SetupStepResult.Warning(UninstallStepNames.Data, $"지우지 못한 항목 {failures.Count}개");
        return SetupStepResult.Passthrough([.. summary.Lines, .. failures]);
    }
}
