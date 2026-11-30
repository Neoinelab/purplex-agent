using System.Globalization;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>로그 문구 L301~L312와 응답 message R1~R11(4.4·4.5절). 포털에서 온 글자는 다듬어 넣는다(BR-6).</summary>
public static class PortalLogMessages
{
    public const string LevelMissing = "level 필드가 없습니다. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.";
    public const string LinesRange = "lines는 1~5000 사이의 정수여야 합니다";
    public const string DirectoryNotFound = "Log directory not found";
    public const string FileNameRequired = "fileName is required";
    public const string RuntimeStopCause = "log_runtime_stop";
    public const string NewRuntimeCause = "새 log_runtime 요청";
    public const string DisconnectedCause = "포털 연결 끊김";
    public const string ShutdownCause = "서비스 멈춤";

    public static string LevelNotAllowed(string level) =>
        $"허용되지 않는 레벨: {RpcInputText.Tidy(level)}. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.";

    public static string DiskBlocked(int usedPercent, int thresholdPercent) =>
        $"디스크 사용률 {Number(usedPercent)}% >= {Number(thresholdPercent)}%. DEBUG 전환이 차단되었습니다.";

    public static string InvalidPath(string fileName) => $"Invalid path: {RpcInputText.Tidy(fileName)}";

    public static string FileNotFound(string fileName) => $"File not found: {RpcInputText.Tidy(fileName)}";

    public static string FileTooLarge(string fileName, long length) =>
        $"File too large: {RpcInputText.Tidy(fileName)} ({Number(length)} bytes, limit 10485760)";

    /// <summary>R10.</summary>
    public static string ReadFailure(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"{failure.GetType().Name}: {failure.Message}";
    }

    public static string LevelChanged(string previous, string current) => $"로그 수준을 바꿨습니다: {previous} -> {current}";

    public static string LevelRejected(string message) => $"로그 수준 변경 요청을 거부했습니다: {message}";

    public static string DriveUnknown(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"로그 드라이브 사용률을 구하지 못해 DEBUG 전환을 허용합니다: {failure.GetType().Name}";
    }

    public static string LiveStarted(string fileName, int lines) =>
        $"실시간 로그 전송을 시작합니다: {fileName} (최근 {Number(lines)}줄 보냄)";

    public static string LiveStopped(string cause) => $"실시간 로그 전송을 멈췄습니다: {cause}";

    public static string LiveReadFailed(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"실시간 로그를 읽지 못했습니다: {failure.GetType().Name}: {failure.Message}";
    }

    public static string ReadFailed(string messageType, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"로그 파일을 읽지 못했습니다 ({messageType}): {failure.GetType().Name}: {failure.Message}";
    }

    public static string ListSent(int count) => $"로그 파일 목록을 보냈습니다: {Number(count)}개";

    public static string DownloadRejected(string message) => $"로그 파일 내려받기 요청을 거부했습니다: {message}";

    public static string DownloadStarted(string fileName, int bytes, int chunks) =>
        $"로그 파일을 보냅니다: {RpcInputText.Tidy(fileName)} ({Number(bytes)}바이트, 조각 {Number(chunks)}개)";

    public static string DownloadStopped(DownloadProgress progress, string cause)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return $"로그 파일 보내기를 멈췄습니다: {RpcInputText.Tidy(progress.FileName)} (조각 {Number(progress.Sent)}/{Number(progress.Total)}개 보냄, {cause})";
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>L312에 적는 파일 이름과 보낸 조각 수·전체 조각 수.</summary>
public sealed record DownloadProgress(string FileName, int Sent, int Total);
