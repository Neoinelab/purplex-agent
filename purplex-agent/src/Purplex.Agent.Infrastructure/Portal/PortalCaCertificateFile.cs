namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>설정한 사설 CA 인증서 파일을 읽는다. 시도마다 읽어 운영자가 고친 파일이 바로 반영되게 한다(BR-14).</summary>
public sealed class PortalCaCertificateFile
{
    private readonly string _path;

    public PortalCaCertificateFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _path = path;
    }

    public string Path => _path;

    public bool IsConfigured => _path.Length > 0;

    public byte[] Read() => File.ReadAllBytes(_path);
}
