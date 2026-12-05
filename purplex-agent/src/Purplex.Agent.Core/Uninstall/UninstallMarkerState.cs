using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// 제거 표시 파일로 "제거 중"을 판단한다(INS-003 BR-7). 물을 때마다 새로 확인한다.
/// 내용과 소유자는 보지 않는다. 데이터 폴더는 관리자만 쓸 수 있기 때문이다.
/// </summary>
public sealed class UninstallMarkerState : IUninstallState
{
    private readonly ISetupSecurity _security;

    public UninstallMarkerState(SetupPaths paths, ISetupSecurity security)
    {
        ArgumentNullException.ThrowIfNull(paths);
        MarkerPath = Path.Combine(paths.ProgramDataDirectory, UninstallFileNames.Marker);
        _security = security;
    }

    public string MarkerPath { get; }

    public bool IsUninstalling
    {
        get
        {
            try
            {
                return _security.Inspect(MarkerPath).Kind == SetupFolderKind.File;
            }
            catch (Exception exception) when (SetupFailure.IsReportable(exception))
            {
                // 알 수 없으면 "제거 아님"이다. 잘못 보낸 unregister는 포털의 등록을 없앤다.
                return false;
            }
        }
    }
}
