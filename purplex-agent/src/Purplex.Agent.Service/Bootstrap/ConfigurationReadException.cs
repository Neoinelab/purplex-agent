namespace Purplex.Agent.Service.Bootstrap;

/// <summary>설정 파일 하나를 읽지 못했다. 메시지에는 경로만 담고 프레임워크 문구·파일 내용은 담지 않는다.</summary>
internal sealed class ConfigurationReadException : Exception
{
    public ConfigurationReadException(string path, Exception inner)
        : base($"설정 파일을 읽을 수 없습니다: {path}", inner)
    {
    }
}
