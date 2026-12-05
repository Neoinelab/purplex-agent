using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>
/// 제거 정리가 쓰는 목록 읽기와 지우기. 연결 지점·기호 링크는 항목 자체만 지우고 가리키는 곳은 열지 않는다(INS-003 BR-35).
/// 남의 폴더 내용이 지워지지 않게 재귀 지우기는 쓰지 않는다. 무엇을 지울지는 Core가 정한다.
/// </summary>
public sealed class UninstallFileSystem : IUninstallFiles
{
    public IReadOnlyList<DataEntry> Entries(string directory)
    {
        // 기본값은 숨김·시스템 항목을 빼고 접근 거부를 조용히 넘긴다. 둘 다 "다 지웠다"는 잘못된 결과가 된다.
        var everything = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
        return new DirectoryInfo(directory)
            .EnumerateFileSystemInfos("*", everything)
            .Select(item => new DataEntry(item.FullName, KindOf(item.Attributes)))
            .ToList();
    }

    public void DeleteFile(string path)
    {
        ClearReadOnly(path, File.GetAttributes(path));
        File.Delete(path);
    }

    public void DeleteDirectory(string path)
    {
        var attributes = File.GetAttributes(path);
        ClearReadOnly(path, attributes);

        // Core는 파일 기호 링크에도 이 메서드를 부른다. 그때는 파일 지우기가 링크만 없앤다.
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            Directory.Delete(path, recursive: false);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static SetupFolderKind KindOf(FileAttributes attributes)
    {
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return SetupFolderKind.ReparsePoint;
        }

        return attributes.HasFlag(FileAttributes.Directory) ? SetupFolderKind.Directory : SetupFolderKind.File;
    }

    private static void ClearReadOnly(string path, FileAttributes attributes)
    {
        if (attributes.HasFlag(FileAttributes.ReadOnly))
        {
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }
}
