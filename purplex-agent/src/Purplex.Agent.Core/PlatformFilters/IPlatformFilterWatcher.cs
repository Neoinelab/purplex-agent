using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>필터 파일 변경 감시 포트. 시작하지 못하면 <see cref="IOException"/>.</summary>
public interface IPlatformFilterWatcher
{
    event EventHandler? Changed;

    void Start();
}

/// <summary>Windows 내장 RPC 필터 파일을 읽는 포트. 파일이나 폴더가 없으면 <see cref="FileNotFoundException"/>·<see cref="DirectoryNotFoundException"/>, 그 밖의 읽기 실패는 다른 IO 예외다.</summary>
public interface IPlatformFilterFile
{
    RuleFileContent Read();
}
