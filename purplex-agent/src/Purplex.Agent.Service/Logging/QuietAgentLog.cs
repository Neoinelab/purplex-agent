using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Service.Logging;

/// <summary>아무것도 남기지 않는 로그를 만든다. 로그 파일을 만들면 안 되는 명령이 Core 계산기를 쓸 때 준다.</summary>
public static class QuietAgentLog
{
    public static IAgentLog Instance { get; } = new SerilogAgentLog(Serilog.Core.Logger.None);
}
