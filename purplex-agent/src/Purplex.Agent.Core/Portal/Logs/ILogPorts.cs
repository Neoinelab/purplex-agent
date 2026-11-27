using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>실행 중인 로거의 수준을 바꾸는 포트(PORTAL-003 BR-12).</summary>
public interface ILogLevelControl
{
    AgentLogLevel Current { get; }

    void Apply(AgentLogLevel level);
}

/// <summary>로그 폴더가 있는 드라이브의 전체·남은 용량. 구하지 못하면 예외를 던진다.</summary>
public interface ILogDriveUsage
{
    DiskSpace Read();
}
