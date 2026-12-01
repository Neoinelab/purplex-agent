using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 목록 묻기 한 번이 남기는 로그 묶음(L313~L317, L410, L411, L413)을 모았다가, 바로 앞 묶음과 글자까지 같으면 버린다(COLL-001 BR-39).
/// 10초마다 같은 목록 로그가 쌓이지 않게 하려는 것이다. 첫 묶음은 늘 남긴다. 묻기는 동시에 하나만 하므로 묶음도 하나다.
/// </summary>
public sealed class CollectorLogBatch : IAgentLog
{
    private readonly object _gate = new();
    private readonly IAgentLog _inner;
    private readonly List<(char Level, string Message)> _current = [];
    private List<(char Level, string Message)>? _previous;

    public CollectorLogBatch(IAgentLog inner)
    {
        _inner = inner;
    }

    public void Information(string message) => Add('I', message);

    public void Warning(string message) => Add('W', message);

    public void Error(string message) => Add('E', message);

    public void Critical(string message) => Add('C', message);

    /// <summary>묻기 한 번이 끝났을 때 부른다. 앞 묶음과 다르면 모은 줄을 차례로 남긴다.</summary>
    public void Flush()
    {
        List<(char Level, string Message)> lines;
        lock (_gate)
        {
            lines = [.. _current];
            _current.Clear();
            if (_previous is not null && _previous.SequenceEqual(lines))
            {
                return;
            }

            _previous = lines;
        }

        foreach (var (level, message) in lines)
        {
            Write(level, message);
        }
    }

    private void Add(char level, string message)
    {
        lock (_gate)
        {
            _current.Add((level, message));
        }
    }

    private void Write(char level, string message)
    {
        switch (level)
        {
            case 'I':
                _inner.Information(message);
                break;
            case 'W':
                _inner.Warning(message);
                break;
            case 'C':
                _inner.Critical(message);
                break;
            default:
                _inner.Error(message);
                break;
        }
    }
}
