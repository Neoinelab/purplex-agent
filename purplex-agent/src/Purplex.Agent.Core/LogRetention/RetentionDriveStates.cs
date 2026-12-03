using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 드라이브마다 "기준 이상" 상태를 기억해 L604·L605·L606을 상태가 바뀔 때 한 번씩만 남긴다(LOG-001 BR-27).
/// 서비스를 다시 시작하면 "기준 아래"에서 시작한다.
/// </summary>
internal sealed class RetentionDriveStates
{
    private readonly IAgentLog _log;
    private readonly int _threshold;
    private readonly Dictionary<string, DriveState> _states = new(StringComparer.OrdinalIgnoreCase);

    public RetentionDriveStates(IAgentLog log, int threshold)
    {
        _log = log;
        _threshold = threshold;
    }

    public int Threshold => _threshold;

    /// <summary>기준 아래에서 이상이 되면 L604.</summary>
    public void Over(string drive, int percent)
    {
        var state = StateOf(drive);
        if (!state.Over)
        {
            state.Over = true;
            _log.Warning(RetentionLogText.DriveOver(drive, percent, _threshold));
        }
    }

    /// <summary>기준 이상에서 아래가 되면 L606.</summary>
    public void Below(string drive, int percent)
    {
        var state = StateOf(drive);
        if (state.Over)
        {
            state.Over = false;
            state.ExhaustedLogged = false;
            _log.Information(RetentionLogText.DriveBelow(drive, percent, _threshold));
        }
    }

    /// <summary>후보를 다 써도 기준 이상이면 L605. 같은 "기준 이상" 상태 동안 한 번이다.</summary>
    public void Exhausted(string drive, int percent)
    {
        var state = StateOf(drive);
        if (!state.ExhaustedLogged)
        {
            state.ExhaustedLogged = true;
            _log.Warning(RetentionLogText.StillOver(drive, percent, _threshold));
        }
    }

    private DriveState StateOf(string drive)
    {
        if (!_states.TryGetValue(drive, out var state))
        {
            state = new DriveState();
            _states[drive] = state;
        }

        return state;
    }

    private sealed class DriveState
    {
        public bool Over { get; set; }

        public bool ExhaustedLogged { get; set; }
    }
}
