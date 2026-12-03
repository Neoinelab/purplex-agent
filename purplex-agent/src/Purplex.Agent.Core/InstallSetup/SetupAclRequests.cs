namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup이 거는 권한의 값 한 곳(BR-23·BR-27·BR-35). 폴더와 파일 구현이 같은 값을 쓴다.</summary>
public static class SetupAclRequests
{
    /// <summary>하위로 물려주고 소유자를 Administrators로 맞춘다. 폴더가 없을 때만 만든다.</summary>
    public static SetupAclRequest ForFolder(string path, bool createFolder) => new()
    {
        Path = path,
        CreateFolder = createFolder,
        Protected = true,
        FullControl = [SetupAccount.System, SetupAccount.Administrators],
        InheritToChildren = true,
        Owner = SetupAccount.Administrators,
    };

    /// <summary>토큰 파일과 그 임시 파일용이다.</summary>
    public static SetupAclRequest ForProtectedFile(string path) => new()
    {
        Path = path,
        Protected = true,
        FullControl = [SetupAccount.System, SetupAccount.Administrators],
        InheritToChildren = false,
    };
}
