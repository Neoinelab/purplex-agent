using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Serilog;
using Serilog.Events;

namespace Purplex.Agent.Service.Logging;

/// <summary>날짜별 로그 파일(agent-YYYYMMDD.log)을 연다. 못 열면 표준 오류에 한 번 알리고 파일 없는 세션을 돌려준다(BR-36).</summary>
public sealed class AgentLogOpener
{
    private const string OutputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

    private readonly ConsoleStreams _console;
    private readonly TimeProvider _time;

    public AgentLogOpener(ConsoleStreams console, TimeProvider time)
    {
        _console = console;
        _time = time;
    }

    public AgentLogSession Open(string? logPath, AgentLogLevel level)
    {
        if (logPath is null)
        {
            return AgentLogSession.Silent(_console.Error);
        }

        try
        {
            ProbeTodaysFile(logPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _console.Error.WriteLine($"로그 파일을 열 수 없습니다: {logPath} ({ex.Message})");
            return AgentLogSession.Silent(_console.Error);
        }

        return AgentLogSession.ToFile(CreateFileLogger(logPath, level), _console.Error);
    }

    // Serilog는 열기 실패를 삼키므로, 같은 날짜 이름의 파일을 먼저 열어 보고 실패를 이 자리에서 드러낸다.
    private void ProbeTodaysFile(string logPath)
    {
        var directory = Path.GetDirectoryName(logPath) ?? throw new ArgumentException("로그 경로에 폴더가 없습니다", nameof(logPath));
        Directory.CreateDirectory(directory);

        var stem = Path.GetFileNameWithoutExtension(logPath);
        var date = _time.GetLocalNow().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var todays = Path.Combine(directory, $"{stem}{date}{Path.GetExtension(logPath)}");
        using var probe = new FileStream(todays, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
    }

    private static Serilog.Core.Logger CreateFileLogger(string logPath, AgentLogLevel level)
    {
        // 프레임워크 범주는 소음이 많아 Warning 미만을 항상 끄되, 운영자가 Error로 올리면 그 선택을 넘지 않게 한다(BR-33).
        var configured = Map(level);
        var frameworkLevel = configured > LogEventLevel.Warning ? configured : LogEventLevel.Warning;

        return new LoggerConfiguration()
            .MinimumLevel.Is(configured)
            .MinimumLevel.Override("Microsoft", frameworkLevel)
            .MinimumLevel.Override("System", frameworkLevel)
            .WriteTo.File(
                logPath,
                outputTemplate: OutputTemplate,
                formatProvider: CultureInfo.InvariantCulture,
                fileSizeLimitBytes: null,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: null,
                encoding: new UTF8Encoding(false))
            .CreateLogger();
    }

    private static LogEventLevel Map(AgentLogLevel level) => level switch
    {
        AgentLogLevel.Debug => LogEventLevel.Debug,
        AgentLogLevel.Warning => LogEventLevel.Warning,
        AgentLogLevel.Error => LogEventLevel.Error,
        _ => LogEventLevel.Information,
    };
}
