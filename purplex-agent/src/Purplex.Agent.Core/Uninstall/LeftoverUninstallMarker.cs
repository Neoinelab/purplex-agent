using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// 서비스가 시작할 때 남아 있는 제거 표시 파일을 지운다(INS-003 BR-9). 서비스 실행에서만 부른다.
/// 서비스가 다시 시작했다면 그 제거는 끝나지 않은 것이다.
/// </summary>
public sealed class LeftoverUninstallMarker
{
    private readonly UninstallMarkerState _marker;
    private readonly IUninstallFiles _files;
    private readonly IAgentLog _log;

    public LeftoverUninstallMarker(UninstallMarkerState marker, IUninstallFiles files, IAgentLog log)
    {
        _marker = marker;
        _files = files;
        _log = log;
    }

    public void Remove()
    {
        if (!_marker.IsUninstalling)
        {
            return;
        }

        try
        {
            _files.DeleteFile(_marker.MarkerPath);
            _log.Warning("남아 있던 제거 표시 파일을 지웠습니다 (제거가 끝나지 않은 것으로 봅니다)");
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            _log.Warning($"남아 있던 제거 표시 파일을 지우지 못했습니다: {exception.GetType().Name}");
        }
    }
}
