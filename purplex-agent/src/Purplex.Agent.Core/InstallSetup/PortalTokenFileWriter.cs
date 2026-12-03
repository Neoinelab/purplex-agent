using System.Text;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>토큰을 컴퓨터 범위 DPAPI로 암호화해 토큰 파일에 쓴다(BR-22, PORTAL-001 4.5절). 읽는 쪽과 엔트로피 글자가 같아야 한다.</summary>
public sealed class PortalTokenFileWriter
{
    public const string EntropyText = "Purplex.Agent.PortalToken.v1";

    private readonly IMachineDataProtector _protector;
    private readonly ISetupFiles _files;

    public PortalTokenFileWriter(IMachineDataProtector protector, ISetupFiles files)
    {
        _protector = protector;
        _files = files;
    }

    public void Write(string path, string token)
    {
        var encrypted = _protector.Protect(
            Encoding.UTF8.GetBytes(token.Trim()),
            Encoding.UTF8.GetBytes(EntropyText),
            SetupProtectionScope.LocalMachine);
        _files.ReplaceProtectedFile(path, encrypted);
    }
}
