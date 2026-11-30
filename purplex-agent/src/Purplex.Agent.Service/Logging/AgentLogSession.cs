using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Serilog;
using Serilog.Core;

namespace Purplex.Agent.Service.Logging;

/// <summary>열린 로그 한 번의 수명. 파일을 쓸 수 없으면 줄은 버리고, 설정 오류만 표준 오류로 대신 알린다.</summary>
public sealed class AgentLogSession : IDisposable
{
    private readonly Logger? _fileLogger;
    private readonly TextWriter _fallback;

    private AgentLogSession(Logger? fileLogger, TextWriter fallback, ILogLevelControl levelControl)
    {
        _fileLogger = fileLogger;
        _fallback = fallback;
        LevelControl = levelControl;
    }

    /// <summary>실행 중에 로그 수준을 바꾸는 입구(PORTAL-003 BR-12). 로그 파일이 없는 세션은 값만 든 대역이다.</summary>
    public ILogLevelControl LevelControl { get; }

    public ILogger Logger => _fileLogger ?? Serilog.Core.Logger.None;

    public static AgentLogSession ToFile(Logger fileLogger, TextWriter fallback, ILogLevelControl levelControl) =>
        new(fileLogger, fallback, levelControl);

    public static AgentLogSession Silent(TextWriter fallback) => new(null, fallback, new ValueLevelControl(AgentLogLevel.Information));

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
