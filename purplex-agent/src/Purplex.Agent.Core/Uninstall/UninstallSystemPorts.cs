using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>폴더 안의 항목 하나. <paramref name="Path"/>는 전체 경로이고, 연결 지점·기호 링크는 <see cref="SetupFolderKind.ReparsePoint"/>다.</summary>
public sealed record DataEntry(string Path, SetupFolderKind Kind);

/// <summary>제거 정리가 목록을 읽고 지우는 포트. 실패는 예외로 알린다. 구현은 Infrastructure다.</summary>
public interface IUninstallFiles
{
    /// <summary>바로 아래 항목만 돌려준다(숨김 포함).</summary>
    IReadOnlyList<DataEntry> Entries(string directory);

    /// <summary>읽기 전용·숨김 파일도 지운다.</summary>
    void DeleteFile(string path);

    /// <summary>빈 폴더나 연결 지점·기호 링크 항목 자체만 지운다. 가리키는 곳의 내용은 건드리지 않는다.</summary>
    void DeleteDirectory(string path);
}

/// <summary>지금 프로세스를 돌리는 계정의 SID. 구현은 Infrastructure다.</summary>
public interface IRunningAccount
{
    string Sid { get; }
}

public enum AgentServiceState
{
    Stopped,
    Active,
    Missing,
}

/// <summary>에이전트 서비스의 상태를 읽는다. 서비스를 시작하거나 멈추지 않는다. 실패는 예외로 알린다.</summary>
public interface IAgentServiceProbe
{
    AgentServiceState Read();
}

/// <summary>LDAP DLL 빼기 신호를 열기만 해서 켠다(INS-003 BR-22). 새로 만들지 않는다.</summary>
public interface IUnloadTrigger
{
    /// <summary>열어서 켰으면 0, 아니면 Windows 오류 코드다.</summary>
    uint OpenAndSet();
}

/// <summary>LSASS가 올린 모듈의 전체 경로 목록. 읽지 못하면 <paramref name="Paths"/>가 null이고 오류 코드가 있다.</summary>
public sealed record LsassModulePaths(IReadOnlyList<string>? Paths, uint ErrorCode);

/// <summary>LSASS 모듈 목록 읽기 포트. LSASS에 쓰지 않는다.</summary>
public interface ILsassModuleList
{
    LsassModulePaths Read();
}

/// <summary>Windows 이벤트 로그 원본 확인과 지우기. 없는 원본을 지우면 예외다.</summary>
public interface IEventSourceRegistry
{
    bool SourceExists(string source);

    void DeleteSource(string source);
}
