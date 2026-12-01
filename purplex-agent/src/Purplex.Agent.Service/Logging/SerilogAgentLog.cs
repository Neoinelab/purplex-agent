using Purplex.Agent.Core.Logging;
using Serilog;

namespace Purplex.Agent.Service.Logging;

/// <summary>Core가 쓰는 운영 로그 포트를 호스트의 Serilog 로거로 잇는다. 문장은 이미 완성되어 있어 메시지 하나로 남긴다.</summary>
public sealed class SerilogAgentLog : IAgentLog
{
    private readonly ILogger _log;

    public SerilogAgentLog(ILogger log)
    {
        _log = log;
    }

    public void Information(string message) => _log.Information("{Message:l}", message);

    public void Warning(string message) => _log.Warning("{Message:l}", message);

    public void Error(string message) => _log.Error("{Message:l}", message);

    public void Critical(string message) => _log.Fatal("{Message:l}", message);
}
