using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>항목 종류에 맞는 지우기를 고른다.</summary>
internal static class DataEntryRemoval
{
    // 연결 지점은 폴더 지우기로 항목만 없앤다. 파일 지우기를 쓰면 구현에 따라 대상을 따라갈 수 있다.
    public static void Delete(IUninstallFiles files, DataEntry entry)
    {
        if (entry.Kind == SetupFolderKind.File)
        {
            files.DeleteFile(entry.Path);
        }
        else
        {
            files.DeleteDirectory(entry.Path);
        }
    }
}
