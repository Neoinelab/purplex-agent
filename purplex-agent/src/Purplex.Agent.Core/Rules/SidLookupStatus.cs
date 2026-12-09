namespace Purplex.Agent.Core.Rules;

/// <summary>이름 하나를 조회한 결과의 종류(AGT-002 BR-1).</summary>
public enum SidLookupStatus
{
    Resolved,

    /// <summary>Windows가 그 이름의 계정이 없다고 답했다. 저절로 낫지 않는다.</summary>
    NameNotFound,

    /// <summary>그 밖의 모든 실패. 도메인에 닿지 못함, AD 준비 전 등이다.</summary>
    TransientFailure,
}
