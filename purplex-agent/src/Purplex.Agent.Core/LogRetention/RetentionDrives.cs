namespace Purplex.Agent.Core.LogRetention;

/// <summary>같은 드라이브에 있는 폴더들. 사용률을 한 번 구하고 파일을 합쳐 다룬다(BR-22).</summary>
public sealed record DriveGroup(string Root, IReadOnlyList<string> Folders);

public static class RetentionDrives
{
    /// <summary>주 로그 폴더가 앞이다. 뿌리는 대소문자를 가리지 않고 묶고, 같은 폴더는 한 번만 넣는다.</summary>
    public static IReadOnlyList<DriveGroup> Group(string mainFolder, string sentFolder)
    {
        ArgumentNullException.ThrowIfNull(mainFolder);
        ArgumentNullException.ThrowIfNull(sentFolder);
        var folders = new[] { mainFolder, sentFolder }.Distinct(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. folders
                .GroupBy(folder => Path.GetPathRoot(folder) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(group => new DriveGroup(group.Key, [.. group])),
        ];
    }
}
