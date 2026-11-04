using Serilog;
using Serilog.Core;

namespace Purplex.Agent.Service.Logging;

/// <summary>열린 로그 한 번의 수명. 파일을 쓸 수 없으면 줄은 버리고, 설정 오류만 표준 오류로 대신 알린다.</summary>
public sealed class AgentLogSession : IDisposable
{
    private readonly Logger? _fileLogger;
    private readonly TextWriter _fallback;

    private AgentLogSession(Logger? fileLogger, TextWriter fallback)
    {
        _fileLogger = fileLogger;
        _fallback = fallback;
    }

    public ILogger Logger => _fileLogger ?? Serilog.Core.Logger.None;

    public static AgentLogSession ToFile(Logger fileLogger, TextWriter fallback) => new(fileLogger, fallback);

    public static AgentLogSession Silent(TextWriter fallback) => new(null, fallback);

    /// <summary>설정 오류를 ERR로 남긴다. 로그 파일이 없으면 표준 오류에만 쓴다(BR-27).</summary>
    public void ReportSettingsErrors(IReadOnlyList<string> errors)
    {
        foreach (var error in errors)
        {
            if (_fileLogger is null)
            {
                _fallback.WriteLine(error);
            }
            else
            {
                _fileLogger.Error("{Error}", error);
            }
        }
    }

    public void Dispose() => _fileLogger?.Dispose();
}
