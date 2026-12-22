using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>남긴 진단 줄을 모으는 Fake.</summary>
public sealed class ListDiagnosticTrace : IDiagnosticTrace
{
    private readonly object _gate = new();
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_gate)
            {
                return [.. _lines];
            }
        }
    }

    public void Write(string message)
    {
        lock (_gate)
        {
            _lines.Add(message);
        }
    }
}
