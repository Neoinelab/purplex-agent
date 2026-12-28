using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Core.Wal;

/// <summary>WAL 로그 문구 L501~L512·L518~L521(PIPE-001 4.8절, 글자 그대로). 이벤트 내용은 넣지 않는다.</summary>
internal static class WalLogText
{
    public const string DiskLimitCause = HealthReasonTexts.DiskLimitCause;
    public const string TooLargeCause = "이벤트가 너무 큼";
    public const string ShutdownLimitCause = "멈출 때 시간 상한 5000ms";

    private const int CauseLength = 200;

    public static string Channel(EventOrigin origin) => origin == EventOrigin.Rpc ? "RPC" : "LDAP";

    public static string Lost(EventOrigin origin, long count, string? cause) =>
        $"WAL에 쓰지 못해 이벤트를 잃었습니다: {Channel(origin)} {Number(count)}개 ({cause})";

    public static string DiskFull(WalFolderLabel folder, double usage, int limit) =>
        $"디스크 사용률이 상한에 이르러 WAL에 쓰지 못합니다: {folder} (사용률 {usage.ToString("0.0", CultureInfo.InvariantCulture)}%, 상한 {Number(limit)}%)";

    public static string WriteHeld(WalFolderLabel folder, string cause) =>
        $"WAL에 쓰지 못해 이벤트를 붙잡아 두고 다시 씁니다: {folder} ({cause})";

    public static string DriveUnreadable(WalFolderLabel folder, Exception error) =>
        $"드라이브 용량을 읽지 못해 디스크 사용률 상한을 확인하지 못한 채 WAL에 씁니다: {folder} ({CauseOf(error)})";

    public static string Resumed(WalFolderLabel folder) => $"WAL 쓰기를 다시 시작합니다: {folder}";

    public static string FolderCreated(WalFolderLabel folder) => $"WAL 폴더를 만들었습니다: {folder}";

    public static string Opened(EventOrigin origin, long pending) =>
        $"이전 실행이 남긴 WAL을 열었습니다: {Channel(origin)} 못 보낸 이벤트 {Number(pending)}개";

    public static string Skipped(EventOrigin origin, string file, (long Offset, long Length) span) =>
        $"WAL의 깨진 부분을 건너뛰었습니다: {Channel(origin)} {file} 위치 {Number(span.Offset)} ({Number(span.Length)}바이트)";

    public static string Unreadable(EventOrigin origin, string file, string cause) =>
        $"WAL에서 읽을 수 없는 이벤트를 버렸습니다: {Channel(origin)} {file} ({cause})";

    public static string AllSent(EventOrigin origin) => $"WAL의 이벤트를 모두 보냈습니다: {Channel(origin)}";

    public static string PositionUnreadable(EventOrigin origin, string cause) =>
        $"WAL 진행 위치를 읽지 못해 처음부터 다시 보냅니다: {Channel(origin)} ({cause})";

    public static string QueueFull(EventOrigin origin, long count) =>
        $"WAL 쓰기 대기열이 가득 차 이벤트를 잃었습니다: {Channel(origin)} {Number(count)}개";

    public static string OpenFailed(WalFolderLabel folder, Exception error) =>
        $"이전 실행이 남긴 WAL을 열지 못했습니다: {folder} ({error.GetType().Name})";

    public static string ReadFailed(EventOrigin origin, string file, Exception error) =>
        $"WAL을 읽지 못해 잠시 뒤 다시 읽습니다: {Channel(origin)} {file} ({error.GetType().Name})";

    public static string ResendFailed(Exception error) =>
        $"WAL 다시 보내기 중 예상하지 못한 예외가 났습니다: {error.GetType().Name}";

    /// <summary>L501의 예외 원인. 줄바꿈과 제어 문자는 공백으로, 앞 200글자.</summary>
    public static string CauseOf(Exception error)
    {
        var text = $"{error.GetType().Name}: {error.Message}";
        var cleaned = new string([.. text.Select(character => char.IsControl(character) ? ' ' : character)]);
        return cleaned.Length <= CauseLength ? cleaned : cleaned[..CauseLength];
    }

    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>로그에 적는 "&lt;채널&gt; &lt;폴더&gt;".</summary>
internal readonly record struct WalFolderLabel(EventOrigin Channel, string Path)
{
    public override string ToString() => $"{WalLogText.Channel(Channel)} {Path}";
}
