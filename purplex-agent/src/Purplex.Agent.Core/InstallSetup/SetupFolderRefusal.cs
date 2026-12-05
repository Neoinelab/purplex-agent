namespace Purplex.Agent.Core.InstallSetup;

/// <summary>
/// 데이터 폴더를 건드려도 되는지의 판단 한 곳(INS-002 BR-28·BR-29). setup과 uninstall이 같은 기준과 글자를 쓴다.
/// </summary>
internal static class SetupFolderRefusal
{
    // 다른 곳을 가리키는 폴더나 낯선 소유자의 폴더에는 권한도 파일도 쓰지 않는다. 없는 폴더는 거부 대상이 아니다.
    public static string? ReasonFor(SetupFolderState state)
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
