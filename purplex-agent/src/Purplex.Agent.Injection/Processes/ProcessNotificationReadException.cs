namespace Purplex.Agent.Injection.Processes;

/// <summary>구독은 살아 있지만 받은 알림 하나의 속성을 읽지 못한 경우를 구분한다.</summary>
public sealed class ProcessNotificationReadException : Exception
{
    public ProcessNotificationReadException()
    {
    }

    public ProcessNotificationReadException(string message)
        : base(message)
    {
    }

    public ProcessNotificationReadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ProcessNotificationReadException(string stage, int errorCode)
        : base("WMI 알림 속성을 읽지 못했습니다")
    {
        Stage = stage;
        HResult = errorCode;
    }

    public string Stage { get; } = "알림 속성";
}
