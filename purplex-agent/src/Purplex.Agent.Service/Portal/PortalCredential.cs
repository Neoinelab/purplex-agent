using Purplex.Agent.Core.Portal;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 서비스가 시작할 때 토큰 파일을 한 번 읽어 인증 헤더 값을 정한다(BR-7). 어느 결과든 연결은 계속한다.
/// 토큰 값은 헤더 값으로만 나가고 로그에는 경로와 원인만 남는다(BR-10).
/// </summary>
public sealed class PortalCredential
{
    private readonly IPortalTokenFile _file;
    private readonly string _path;
    private readonly PortalLogger _log;
    private string? _authorization;

    public PortalCredential(IPortalTokenFile file, ExecutionEnvironment environment, PortalLogger log)
    {
        _file = file;
        _path = PortalTokenFilePath.For(environment);
        _log = log;
    }

    /// <summary>헤더 값 전체(<c>Bearer ...</c>). 토큰을 쓸 수 없으면 null이다.</summary>
    public string? Authorization => Volatile.Read(ref _authorization);

    public void Load()
    {
        var read = _file.Read();
        switch (read.State)
        {
            case PortalTokenFileState.Missing:
                _log.Warn(PortalLogText.TokenMissing(_path));
                break;
            case PortalTokenFileState.Decrypted:
                UseText(read.Text ?? string.Empty);
                break;
            default:
                Unusable(PortalLogText.TokenFailureCause(read));
                break;
        }
    }

    private void UseText(string text)
    {
        var token = PortalTokenParser.Parse(text);
        if (token is null)
        {
            Unusable(PortalLogText.TokenFormatInvalid);
            return;
        }

        Volatile.Write(ref _authorization, PortalBearerHeader.Value(token));
        _log.Info(PortalLogText.TokenRead(_path));
    }

    private void Unusable(string cause) => _log.Error(PortalLogText.TokenUnusable(_path, cause));
}
