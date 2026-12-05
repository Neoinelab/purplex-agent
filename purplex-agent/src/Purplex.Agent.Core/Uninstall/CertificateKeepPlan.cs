namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// 데이터 정리가 남길 인증서 폴더, 또는 정리 전체를 건너뛸 까닭(INS-003 BR-33).
/// 지운 고객 인증서는 되돌릴 수 없으므로, 저장된 경로를 데이터 폴더와 가를 수 없으면 아무것도 지우지 않게 한다.
/// </summary>
internal sealed record CertificateKeepPlan
{
    private const string CertificateFolderName = "certs";
    private const char ShortNameMark = '~';
    private const string ShortNameReason = "TLS_CERT_DIR에 짧은 이름 표기 ~가 있어 건너뜁니다";
    private const string CoversDataReason = "TLS_CERT_DIR이 데이터 폴더이거나 그 상위 폴더라 건너뜁니다";

    public required IReadOnlySet<string> Folders { get; init; }

    /// <summary>값이 있으면 데이터 폴더의 어떤 항목도 지우지 않는다.</summary>
    public string? SkipReason { get; init; }

    // 데이터 폴더 밖의 경로는 훑는 대상이 아니라서 목록에 있어도 영향이 없다.
    public static CertificateKeepPlan For(string dataDirectory, string? storedFolder)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(dataDirectory, CertificateFolderName) };
        if (storedFolder is null)
        {
            return new CertificateKeepPlan { Folders = folders };
        }

        // 전체 경로로 바꾸면 있는 짧은 이름은 긴 이름이 되기도 해서, 저장된 값 그대로 본다.
        if (storedFolder.Contains(ShortNameMark))
        {
            return new CertificateKeepPlan { Folders = folders, SkipReason = ShortNameReason };
        }

        if (!Path.IsPathFullyQualified(storedFolder))
        {
            return new CertificateKeepPlan { Folders = folders };
        }

        var custom = Normalize(storedFolder);
        folders.Add(custom);
        return new CertificateKeepPlan { Folders = folders, SkipReason = Covers(custom, Normalize(dataDirectory)) ? CoversDataReason : null };
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    // 폴더 경계로 비교한다. 드라이브 루트는 끝 구분자를 떼어도 남으므로 한 번만 붙인다.
    private static bool Covers(string folder, string dataDirectory)
    {
        var prefix = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        return string.Equals(folder, dataDirectory, StringComparison.OrdinalIgnoreCase)
            || dataDirectory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
