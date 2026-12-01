using Purplex.Agent.Core.Health;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Commands;

/// <summary>
/// <c>status</c> 하위 명령. 서비스가 마지막으로 쓴 상태 파일을 읽어 보여 줄 뿐이고 판정·설정 읽기·로그 파일 만들기는 하지 않는다(HEALTH-001 BR-32).
/// 파일이 없거나 읽지 못하는 경우만 여기서 처리하고, 읽은 뒤의 글자와 종료 코드는 Core가 정한다.
/// </summary>
public sealed class StatusCommand
{
    private const string FileName = "agent-status.json";

    private readonly ConsoleStreams _console;
    private readonly ExecutionEnvironment _environment;
    private readonly TimeProvider _clock;

    public StatusCommand(ConsoleStreams console, ExecutionEnvironment environment, TimeProvider clock)
    {
        _console = console;
        _environment = environment;
        _clock = clock;
    }

    public int Run()
    {
        var path = Path.Combine(_environment.ProgramDataDirectory, FileName);
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Fail($"상태 파일이 없습니다: {path}. 서비스가 실행 중인지 확인하세요");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Fail($"상태 파일을 읽을 수 없습니다: {path} ({ex.Message})");
        }

        var result = StatusCommandOutput.Render(new StatusFileContent(path, bytes), _clock.GetUtcNow());
        foreach (var line in result.OutputLines)
        {
            _console.Output.WriteLine(line);
        }

        foreach (var line in result.ErrorLines)
        {
            _console.Error.WriteLine(line);
        }

        return result.ExitCode;
    }

    private int Fail(string message)
    {
        _console.Error.WriteLine(message);
        return ExitCodes.UsageError;
    }
}
