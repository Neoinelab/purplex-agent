namespace Purplex.Agent.Core.InstallSetup;

/// <summary>단계 실패를 기록 줄로 바꿔도 되는 예외인지 가른다. 취소는 기록하지 않고 그대로 올린다.</summary>
internal static class SetupFailure
{
    // 포트 구현이 DPAPI·ACL 때문에 IOException 밖의 예외도 던질 수 있어 범위를 좁히지 않는다.
    public static bool IsReportable(Exception exception) => exception is not OperationCanceledException;
}
