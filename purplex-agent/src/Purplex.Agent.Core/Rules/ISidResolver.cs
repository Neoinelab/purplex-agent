namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 계정 이름과 SDDL 별칭 하나를 SID로 푸는 포트(BR-63). 실패는 예외가 아니라 원인으로 돌려준다(AGT-002 BR-1).
/// 여러 스레드가 동시에 부를 수 있다.
/// </summary>
public interface ISidResolver
{
    SidLookupResult Resolve(RuleLookup lookup);
}
