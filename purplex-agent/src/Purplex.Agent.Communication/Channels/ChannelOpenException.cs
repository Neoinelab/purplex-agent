namespace Purplex.Agent.Communication.Channels;

/// <summary>통로 객체를 쓸 수 없을 때의 오류. Message가 BR-17의 문구이고 상태 사유에 그대로 붙는다.</summary>
public sealed class ChannelOpenException : Exception
{
    public ChannelOpenException()
    {
    }

    public ChannelOpenException(string message)
        : base(message)
    {
    }

    public ChannelOpenException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static ChannelOpenException OwnerNotAllowed(string name) => new($"객체 소유자가 허용되지 않습니다 ({name})");

    public static ChannelOpenException AclMismatch(string name) => new($"객체 권한이 기대와 다릅니다 ({name})");

    public static ChannelOpenException TooSmall(string name) => new($"공유 메모리 크기가 작습니다 ({name})");

    public static ChannelOpenException OsFailure(string name, int errorCode) => new($"객체를 열지 못했습니다 ({name}, 오류 {errorCode})");
}
