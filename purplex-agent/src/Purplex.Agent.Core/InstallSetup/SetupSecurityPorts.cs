namespace Purplex.Agent.Core.InstallSetup;

public enum SetupFolderKind
{
    Missing,
    Directory,
    File,
    ReparsePoint,
}

public enum SetupOwner
{
    System,
    Administrators,
    Other,
}

public enum SetupAccount
{
    System,
    Administrators,
}

public sealed record SetupFolderState(SetupFolderKind Kind, SetupOwner Owner);

/// <summary>권한 요청 하나. 보호된 DACL과 전체 권한을 줄 계정만 정하고 Windows 표현은 구현이 고른다.</summary>
public sealed record SetupAclRequest
{
    public required string Path { get; init; }

    public bool CreateFolder { get; init; }

    public bool Protected { get; init; }

    public IReadOnlyList<SetupAccount> FullControl { get; init; } = [];

    public bool InheritToChildren { get; init; }

    public SetupAccount? Owner { get; init; }
}

/// <summary>폴더 상태 조회와 권한 걸기 포트. 실패는 예외로 알린다. 구현은 Infrastructure다.</summary>
public interface ISetupSecurity
{
    SetupFolderState Inspect(string path);

    void Apply(SetupAclRequest request);
}
