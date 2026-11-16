namespace Purplex.Agent.Core.Startup;

/// <summary>기존 보호의 재연결과 현재 위험 구간의 새 주입 결과를 구분한다.</summary>
internal sealed class SharedRiskAttempts
{
    private readonly HashSet<string> _settled = new(StringComparer.Ordinal);
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _results = new(StringComparer.Ordinal);

    public void BeginWindow() => _results.Clear();

    public void Begin(string participant)
    {
        _settled.Remove(participant);
        _results.Remove(participant);
        _running.Add(participant);
    }

    public void Reconnect(string participant)
    {
        if (!_running.Contains(participant))
        {
            _settled.Add(participant);
        }
    }

    public void Complete(string participant, bool certainFailure)
    {
        _running.Remove(participant);
        _settled.Add(participant);
        _results[participant] = certainFailure;
    }

    public bool CanRevert(IEnumerable<string> participants) =>
        _running.Count == 0 && _results.Count > 0 &&
        participants.All(_settled.Contains) && _results.Values.All(certain => certain);
}
