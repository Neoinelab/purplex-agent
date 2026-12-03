namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup이 파일을 쓰는 포트. 실패는 예외로 알린다. 구현은 Infrastructure다.</summary>
public interface ISetupFiles
{
    void EnsureDirectory(string path);

    /// <summary>같은 폴더의 임시 파일에 다 쓴 뒤 이름을 바꿔 대체한다(반쯤 쓴 파일을 읽지 않게).</summary>
    void ReplaceFile(string path, byte[] content);

    /// <summary>같은 이름의 파일·폴더가 이미 있으면 아무것도 쓰지 않고 false다.</summary>
    bool CreateIfAbsent(string path, byte[] content);

    /// <summary>
    /// 임시 파일을 빈 채로 만들어 권한을 건 뒤 내용을 쓰고 숨김 특성을 켜서 이름을 바꾼다.
    /// 권한이 넓은 순간이 없게 하려는 순서다(BR-24).
    /// </summary>
    void ReplaceProtectedFile(string path, byte[] content);
}

public enum SetupProtectionScope
{
    CurrentUser,
    LocalMachine,
}

/// <summary>DPAPI 암호화 포트. 구현은 Infrastructure다.</summary>
public interface IMachineDataProtector
{
    byte[] Protect(byte[] data, byte[] entropy, SetupProtectionScope scope);
}
