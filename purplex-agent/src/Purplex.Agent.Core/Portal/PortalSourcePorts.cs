using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Portal;

/// <summary>재연결 대기의 무작위 폭에 쓰는 난수. 0 이상 1 미만(BR-21).</summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "PORTAL-001 테스트 계약이 정한 멤버 이름이다. 이 프로젝트는 C#만 쓴다.")]
public interface IPortalRandom
{
    double Next();
}

/// <summary>agentIp 원천. 포털 호스트로 가는 경로의 로컬 IPv4이고 구하지 못하면 0.0.0.0이다(BR-29).</summary>
public interface IAgentIpSource
{
    string Local(string portalHost);
}

/// <summary>이번 멈춤이 제품 제거 때문인지(BR-58). 제거 표시 파일로 판단한다(INS-003 BR-7).</summary>
public interface IUninstallState
{
    bool IsUninstalling { get; }
}
