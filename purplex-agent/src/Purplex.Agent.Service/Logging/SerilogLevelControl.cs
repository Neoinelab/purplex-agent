using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Logging;

/// <summary>
/// 열린 로거의 수준 스위치 둘(에이전트 범주, 프레임워크 범주)을 함께 바꾼다(PORTAL-003 BR-12, AGT-001 BR-33).
/// 프레임워크 범주는 늘 Warning 이상이고 운영자가 Error로 올리면 그 선택을 넘지 않게 한다.
/// </summary>
public sealed class SerilogLevelControl : ILogLevelControl
{
    private readonly LoggingLevelSwitch _agent;
    private readonly LoggingLevelSwitch _framework;

    public SerilogLevelControl(LoggingLevelSwitch agent, LoggingLevelSwitch framework)
    {
        _agent = agent;
        _framework = framework;
    }

    public AgentLogLevel Current => _agent.MinimumLevel switch
    {
        LogEventLevel.Debug or LogEventLevel.Verbose => AgentLogLevel.Debug,
        LogEventLevel.Warning => AgentLogLevel.Warning,
        LogEventLevel.Error or LogEventLevel.Fatal => AgentLogLevel.Error,
        _ => AgentLogLevel.Information,
    };

    public void Apply(AgentLogLevel level)
    {
        var configured = Map(level);
        _agent.MinimumLevel = configured;
        _framework.MinimumLevel = configured > LogEventLevel.Warning ? configured : LogEventLevel.Warning;
    }

    public static LogEventLevel Map(AgentLogLevel level) => level switch
    {
        AgentLogLevel.Debug => LogEventLevel.Debug,
        AgentLogLevel.Warning => LogEventLevel.Warning,
        AgentLogLevel.Error => LogEventLevel.Error,
        _ => LogEventLevel.Information,
    };
}

/// <summary>로그 파일이 없는 세션의 수준 대역. 값만 들고 있다(PORTAL-003 BR-12).</summary>
public sealed class ValueLevelControl : ILogLevelControl
{
    private int _level;

    public ValueLevelControl(AgentLogLevel level)
    {
        _level = (int)level;
    }

    public AgentLogLevel Current => (AgentLogLevel)Volatile.Read(ref _level);

    public void Apply(AgentLogLevel level) => Volatile.Write(ref _level, (int)level);
}
