namespace Purplex.Agent.Core.Applying;

/// <summary>후킹 설정 문서를 쓰게 한 입구. 거부·시간 초과 때의 처리가 출처마다 다르다(BR-69).</summary>
public enum ApplyOrigin
{
    Startup,
    OperatorEdit,
    PortalDeploy,
    Rollback,
}
