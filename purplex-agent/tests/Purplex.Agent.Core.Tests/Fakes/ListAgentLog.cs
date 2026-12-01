using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>남긴 로그 문장을 모으는 Fake. Communication.Tests도 링크해서 쓴다.</summary>
public sealed class ListAgentLog : IAgentLog
{
    private readonly object _gate = new();
    private readonly List<string> _information = [];
    private readonly List<string> _warnings = [];
    private readonly List<string> _errors = [];
    private readonly List<string> _criticals = [];

    public IReadOnlyList<string> Infos => Copy(_information);

    public IReadOnlyList<string> Warnings => Copy(_warnings);

    public IReadOnlyList<string> Errors => Copy(_errors);

    /// <summary>심각(Critical) 수준 로그(PIPE-001 BR-69).</summary>
    public IReadOnlyList<string> Criticals => Copy(_criticals);

    public IReadOnlyList<string> All => Copy([.. _information, .. _warnings, .. _errors, .. _criticals]);

    void IAgentLog.Information(string message) => Add(_information, message);

    public void Warning(string message) => Add(_warnings, message);

    public void Error(string message) => Add(_errors, message);

    public void Critical(string message) => Add(_criticals, message);

    private void Add(List<string> target, string message)
    {
        lock (_gate)
        {
            target.Add(message);
        }
    }

    private List<string> Copy(List<string> source)
    {
        lock (_gate)
        {
            return [.. source];
        }
    }
}
