namespace Purplex.Agent.Core.LogRetention;

/// <summary>정리할 폴더와 그 폴더의 이름 규칙.</summary>
internal sealed record RetentionSource(string Folder, RetentionNameMatcher Matcher);

/// <summary>회차 처음에 읽은 목록. 정리 대상, 지난 실행이 남긴 임시 압축 파일, 목록을 읽은 폴더.</summary>
internal sealed record RetentionScan(
    IReadOnlyList<RetentionTarget> Targets,
    IReadOnlyList<string> TemporaryPaths,
    IReadOnlyList<string> ListedFolders);

/// <summary>폴더 목록을 회차에 한 번씩만 읽는다(LOG-001 BR-30). 못 읽는 폴더만 빼고 L609를 한 번 남긴다.</summary>
internal sealed class RetentionScanner
{
    private readonly IReadOnlyList<RetentionSource> _sources;
    private readonly ILogFileStore _files;
    private readonly RetentionWarnings _warnings;

    public RetentionScanner(IReadOnlyList<RetentionSource> sources, ILogFileStore files, RetentionWarnings warnings)
    {
        _sources = sources;
        _files = files;
        _warnings = warnings;
    }

    public RetentionScan Scan()
    {
        var targets = new List<RetentionTarget>();
        var temporaries = new List<string>();
        var listed = new List<string>();
        foreach (var folder in _sources.Select(source => source.Folder).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (TryList(folder) is not { } files)
            {
                continue;
            }

            listed.Add(folder);
            var matchers = _sources.Where(source => string.Equals(source.Folder, folder, StringComparison.OrdinalIgnoreCase)).Select(source => source.Matcher).ToList();
            foreach (var file in files)
            {
                var path = Path.Combine(folder, file.Name);
                if (matchers.Any(matcher => matcher.IsLeftoverTemporary(file.Name)))
                {
                    temporaries.Add(path);
                }
                else if (TargetOf(path, file, matchers) is { } target)
                {
                    targets.Add(target);
                }
            }
        }

        return new RetentionScan(targets, temporaries, listed);
    }

    private static RetentionTarget? TargetOf(string path, RetentionFileInfo file, IReadOnlyList<RetentionNameMatcher> matchers)
    {
        foreach (var matcher in matchers)
        {
            if (matcher.Match(file.Name) is { } name)
            {
                return new RetentionTarget { FullPath = path, Date = name.Date, IsCompressed = name.IsCompressed, Length = file.Length };
            }
        }

        return null;
    }

    private IReadOnlyList<RetentionFileInfo>? TryList(string folder)
    {
        try
        {
            var files = _files.List(folder);
            _warnings.FolderRead(folder);
            return files;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            _warnings.FolderUnreadable(folder, failure.GetType().Name);
            return null;
        }
    }
}
