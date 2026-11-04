using System.Text;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>
/// 저장소 contracts/ 의 표본 파일을 읽는 테스트 지원 코드. 네이티브 purplex-hostkit/core/contract_samples.h와 규칙이 같다:
/// 시작 위치에서 위로 올라가며 contracts/ 를 찾고, CRLF를 LF로 바꾸고, 끝의 줄바꿈을 모두 지운다. Service.Tests도 링크해서 쓴다.
/// </summary>
public static class ContractSamples
{
    private const string FolderName = "contracts";

    public static string ReadText(string relativePath) => ReadText(relativePath, AppContext.BaseDirectory);

    public static string ReadText(string relativePath, string startDirectory)
    {
        var path = Path.Combine(LocateContractsRoot(startDirectory), relativePath);
        var raw = new UTF8Encoding(false).GetString(File.ReadAllBytes(path));
        return raw.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
    }

    public static string PathOf(string relativePath) =>
        Path.Combine(LocateContractsRoot(AppContext.BaseDirectory), relativePath);

    public static string RepositoryRoot() =>
        Path.GetDirectoryName(LocateContractsRoot(AppContext.BaseDirectory))!;

    private static string LocateContractsRoot(string startDirectory)
    {
        var candidate = new DirectoryInfo(startDirectory);
        while (candidate is not null && !HoldsContractsFolder(candidate))
        {
            candidate = candidate.Parent;
        }

        if (candidate is null)
        {
            throw new DirectoryNotFoundException($"contracts/ 폴더를 찾지 못했습니다 (시작: {startDirectory})");
        }

        return Path.Combine(candidate.FullName, FolderName);
    }

    // 대소문자를 가리지 않는 파일 시스템에서 소스 폴더 Contracts 와 겹치지 않도록 이름을 글자 그대로 비교한다.
    private static bool HoldsContractsFolder(DirectoryInfo directory) =>
        directory.EnumerateDirectories().Any(child => child.Name == FolderName);
}
