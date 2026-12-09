namespace Purplex.Agent.Core.Applying;

/// <summary>후킹 설정 문서를 쓰게 한 입구. 거부·시간 초과 때의 처리가 출처마다 다르다(BR-69).</summary>
public enum ApplyOrigin
{
    Startup,
    OperatorEdit,
    PortalDeploy,
    Rollback,

    /// <summary>그룹 SID가 바뀌어 같은 규칙을 다시 보냄. 운영자 편집처럼 되돌리되 앞선 실패 알림은 지우지 않는다(AGT-002 BR-9).</summary>
    SidRefresh,
}
