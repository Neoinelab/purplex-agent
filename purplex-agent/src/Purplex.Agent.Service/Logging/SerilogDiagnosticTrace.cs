using Purplex.Agent.Core.Logging;
using Serilog;

namespace Purplex.Agent.Service.Logging;

/// <summary>진단 줄을 Serilog의 Debug 수준으로 남긴다. 로그 수준이 Debug보다 높으면 Serilog가 버린다.</summary>
public sealed class SerilogDiagnosticTrace : IDiagnosticTrace
{
    private readonly ILogger _log;

    public SerilogDiagnosticTrace(ILogger log)
    {
        _log = log;
    }

    public void Write(string message) => _log.Debug("{Message:l}", message);
}
