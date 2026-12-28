namespace Purplex.Agent.Core.Startup;

/// <summary>함수 위치를 계산한 파일과 LSASS에 올라간 DLL이 같은 빌드인지 확인하는 포트(LDAP-002 BR-101).</summary>
public interface ILoadedBuildCheck
{
    /// <summary>같은 빌드이면 null, 다르거나 확인하지 못하면 주입 시도의 실패 결과.</summary>
    AttemptResult? FindProblem(int processId);
}
