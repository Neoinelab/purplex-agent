using System.Globalization;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>로그 정리 문구 L601~L609(LOG-001 4.4절). 파일 내용과 예외 메시지는 넣지 않고 예외 형식 이름만 쓴다(BR-37).</summary>
public static class RetentionLogText
{
    /// <summary>L601. 압축·삭제·실패가 모두 0이면 남기지 않으므로 null이다(BR-36).</summary>
    public static string? Summary(RetentionRoundResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Compressed == 0 && result.Deleted == 0 && result.Failed == 0)
        {
            return null;
        }

        return $"로그 정리를 마쳤습니다 (압축 {Number(result.Compressed)}개, 삭제 {Number(result.Deleted)}개, 건너뜀 {Number(result.Skipped)}개, 실패 {Number(result.Failed)}개, 줄어든 바이트 {Number(result.ReducedBytes)})";
    }

    public static string CompressFailed(string fileName, string failureType) =>
        $"로그 파일을 압축하지 못했습니다: {fileName} ({failureType})";

    public static string RemoveFailed(string fileName, string failureType) =>
        $"로그 파일을 지우지 못했습니다: {fileName} ({failureType})";

    public static string DriveOver(string drive, int percent, int threshold) =>
        $"로그 드라이브 사용률이 기준 이상이라 오래된 로그부터 압축하고 지웁니다 ({drive}, 사용률 {Number(percent)}%, 기준 {Number(threshold)}%)";

    public static string StillOver(string drive, int percent, int threshold) =>
        $"로그를 정리했지만 로그 드라이브 사용률이 아직 기준 이상입니다 ({drive}, 사용률 {Number(percent)}%, 기준 {Number(threshold)}%)";

    public static string DriveBelow(string drive, int percent, int threshold) =>
        $"로그 드라이브 사용률이 기준 아래로 내려갔습니다 ({drive}, 사용률 {Number(percent)}%, 기준 {Number(threshold)}%)";

    /// <summary>L607. reason은 예외 형식 이름이고, 예외가 아니면 "전체 용량 0"이다.</summary>
    public static string UsageUnknown(string drive, string reason) =>
        $"로그 드라이브 사용률을 구하지 못해 적극 정리를 하지 않습니다 ({drive}): {reason}";

    public static string RoundFailed(string failureType) => $"로그 정리 중 오류가 났습니다: {failureType}";

    public static string FolderUnreadable(string folder, string failureType) =>
        $"로그 폴더를 읽지 못했습니다: {folder} ({failureType})";

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
