namespace Purplex.Agent.Core.InstallSetup;

public enum ServiceRestartResult
{
    Restarted,
    NotRunning,
}

/// <summary>돌고 있는 에이전트 서비스를 멈췄다가 다시 시작한다(INS-002 BR-61).</summary>
public interface IAgentServiceRestarter
{
    ServiceRestartResult Restart();
}
