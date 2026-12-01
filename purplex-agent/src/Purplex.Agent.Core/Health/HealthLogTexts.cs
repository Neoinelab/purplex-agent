namespace Purplex.Agent.Core.Health;

/// <summary>판정 로그 H5·H7의 문구(4.7절). 판정과 멈출 때 기록이 같은 글자를 쓰게 한 곳에 둔다.</summary>
public static class HealthLogTexts
{
    public static string FileWriteFailed(string path, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return $"상태 파일을 쓰지 못했습니다: {path} ({exception.GetType().Name})";
    }

    public static string RoundFailed(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return $"상태 판정 중 오류가 났습니다: {exception.GetType().Name}";
    }
}
