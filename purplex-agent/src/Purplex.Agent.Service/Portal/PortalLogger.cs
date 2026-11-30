using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Service.Portal;

/// <summary>포털 로그 한 곳. 문장은 Core가 완성하고, 디버그는 에이전트 로그 포트에 없어 Serilog로 남긴다.</summary>
public sealed class PortalLogger
{
    private readonly IAgentLog _log;
    private readonly Serilog.ILogger _debug;

    public PortalLogger(IAgentLog log, Serilog.ILogger debug)
    {
        _log = log;
        _debug = debug;
    }

    public void Info(string message) => _log.Information(message);

    public void Warn(string message) => _log.Warning(message);

    public void Error(string message) => _log.Error(message);

    public void Debug(string message) => _debug.Debug("{Message:l}", message);
}
