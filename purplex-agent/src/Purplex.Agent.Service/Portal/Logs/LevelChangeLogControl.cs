using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>
/// 수준을 바꾸기 전에 L301을 먼저 남기는 감싸개(PORTAL-003 BR-15). 바꾸기 전 수준이 Information 이하일 때만 먼저 남기고,
/// 그렇지 않으면 바꾼 뒤에 남게 둔다. 먼저 남긴 줄은 Core가 만든 같은 줄이 두 번 남지 않게 알려 준다.
/// </summary>
public sealed class LevelChangeLogControl : ILogLevelControl
{
    private readonly ILogLevelControl _inner;
    private readonly PortalLogger _log;
    private readonly IEnumerable<IHookDebugTarget> _debugTargets;
    private string? _logged;

    public LevelChangeLogControl(ILogLevelControl inner, PortalLogger log, IEnumerable<IHookDebugTarget> debugTargets)
    {
        _debugTargets = debugTargets;
        _inner = inner;
        _log = log;
    }

    public AgentLogLevel Current => _inner.Current;

    public void Apply(AgentLogLevel level)
    {
        var previous = _inner.Current;
        if (previous <= AgentLogLevel.Information)
        {
            _logged = PortalLogMessages.LevelChanged(PortalLogLevels.Text(previous), PortalLogLevels.Text(level));
            _log.Info(_logged);
        }

        _inner.Apply(level);
        foreach (var target in _debugTargets)
        {
            target.PublishDebugFlag();
        }
    }

    /// <summary>이번 요청에서 먼저 남긴 L301 글자를 꺼내고 지운다. 없으면 null이다.</summary>
    public string? TakeLogged()
    {
        var logged = _logged;
        _logged = null;
        return logged;
    }
}
