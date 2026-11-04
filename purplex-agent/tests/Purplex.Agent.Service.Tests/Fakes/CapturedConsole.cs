using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Tests.Fakes;

/// <summary>표준 출력·오류 대신 문자열로 받는다. 프로세스의 Console을 바꾸지 않는다.</summary>
public sealed class CapturedConsole : IDisposable
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public ConsoleStreams Streams => new() { Output = _output, Error = _error };

    public string OutputText => _output.ToString();

    public string ErrorText => _error.ToString();

    public IReadOnlyList<string> OutputLines => LinesOf(OutputText);

    public IReadOnlyList<string> ErrorLines => LinesOf(ErrorText);

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
    }

    private static string[] LinesOf(string text) =>
        text.Length == 0 ? [] : text.TrimEnd('\r', '\n').Split(["\r\n", "\n"], StringSplitOptions.None);
}
