using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.WindowsLog;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>기다림 없이 끝나는 단계들: 표시 파일 확인, 필터, 토큰, 설치 입력값, 이벤트 로그 원본(INS-003 BR-16·BR-27·BR-32·BR-36·BR-37).</summary>
internal sealed class SingleCallRemovalSteps
{
    private const string PortalTokenFileName = ".portal-token";

    private readonly SetupPaths _paths;
    private readonly UninstallPorts _ports;

    public SingleCallRemovalSteps(SetupPaths paths, UninstallPorts ports)
    {
        _paths = paths;
        _ports = ports;
    }

    public SetupStepResult Marker()
    {
        var path = Path.Combine(_paths.ProgramDataDirectory, UninstallFileNames.Marker);
        return _ports.Data.Security.Inspect(path).Kind == SetupFolderKind.File
            ? SetupStepResult.Done(UninstallStepNames.Marker)
            : SetupStepResult.Warning(UninstallStepNames.Marker, "없습니다. 포털에 unregister가 가지 않았을 수 있습니다");
    }

    public SetupStepResult PlatformFilters()
    {
        var result = _ports.Protection.Filters.RemoveAll();
        return result.Succeeded
            ? SetupStepResult.Done(UninstallStepNames.PlatformFilters, PlatformFilterRemovalText.Removed(result.Value!))
            : SetupStepResult.Warning(UninstallStepNames.PlatformFilters, PlatformFilterRemovalText.Failed(result.Failure!.Value));
    }

    // 파일 내용은 읽지 않는다. 토큰이 어떤 줄에도 실리지 않게 하려는 것이다.
    public SetupStepResult PortalToken()
    {
        var path = Path.Combine(_paths.ProgramDataDirectory, PortalTokenFileName);
        var kind = _ports.Data.Security.Inspect(path).Kind;
        if (kind == SetupFolderKind.Missing)
        {
            return SetupStepResult.Done(UninstallStepNames.PortalToken, "파일이 없습니다");
        }

        DataEntryRemoval.Delete(_ports.Data.Entries, new DataEntry(path, kind));
        return SetupStepResult.Done(UninstallStepNames.PortalToken);
    }

    public SetupStepResult InstallSettings(bool keepsData)
    {
        if (keepsData)
        {
            return SetupStepResult.Done(UninstallStepNames.InstallSettings, "KEEP_DATA=1이라 남깁니다");
        }

        _ports.Machine.Settings.DeleteKey();
        return SetupStepResult.Done(UninstallStepNames.InstallSettings);
    }

    public SetupStepResult EventSource()
    {
        var sources = _ports.Machine.EventSources;
        if (sources.SourceExists(WindowsEventLogOutput.SourceName))
        {
            sources.DeleteSource(WindowsEventLogOutput.SourceName);
        }

        return SetupStepResult.Done(UninstallStepNames.EventSource);
    }
}
