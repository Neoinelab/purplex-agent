using System.Globalization;

namespace Purplex.Agent.Core.Collector;

/// <summary>로그 문구 L401~L413(L414는 그 경고를 남기는 EventConsumer에만 둔다, COLL-001 4.7절, 글자 그대로). 이벤트 내용, 인증서 내용, 포털 토큰은 넣지 않는다.</summary>
public static class CollectorLogText
{
    /// <summary>L409. 조립할 때 한 번 남긴다.</summary>
    public const string SkipVerify = "Collector 인증서 검증을 생략합니다 (GrpcInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요";

    public static string WithoutClientCertificate(string cause) => $"{cause}: 클라이언트 인증서 없이 연결합니다";

    public static string WithoutVerification(string cause) => $"{cause}: 서버 인증서를 검증하지 않고 연결합니다";

    public static string TargetsChanged(CollectorChannel channel, IReadOnlyList<string> addresses) =>
        $"Collector 전송 대상을 바꿨습니다: {CollectorChannelName.Of(channel)} {Count(addresses.Count)}개 ({string.Join(", ", addresses)})";

    public static string NoTargets(CollectorChannel channel) => $"Collector 전송 대상이 없습니다: {CollectorChannelName.Of(channel)}";

    public static string SendFailed(CollectorChannel channel, string address, string cause) =>
        $"Collector로 보내지 못했습니다: {CollectorChannelName.Of(channel)} {address}: {cause}";

    public static string SendResumed(CollectorChannel channel, string address) =>
        $"Collector로 다시 보내기 시작했습니다: {CollectorChannelName.Of(channel)} {address}";

    public static string StreamClosed(CollectorChannel channel, string address, CollectorStreamTally tally) =>
        $"Collector 스트림을 닫았습니다: {CollectorChannelName.Of(channel)} {address} ({Tally(tally)})";

    public static string StreamShort(CollectorChannel channel, string address, CollectorStreamTally tally) =>
        $"Collector가 일부 이벤트를 받지 못했습니다: {CollectorChannelName.Of(channel)} {address} ({Tally(tally)})";

    public static string TooLarge(CollectorChannel channel, string eventType, long size) =>
        $"너무 큰 이벤트를 Collector로 보내지 않았습니다: {CollectorChannelName.Of(channel)} {eventType} ({Count(size)}바이트, 상한 {Count(CollectorMessageLimit.MaxBytes)})";

    public static string CloseFailed(CollectorChannel channel, string address, string cause) =>
        $"Collector 스트림 닫기를 마치지 못했습니다: {CollectorChannelName.Of(channel)} {address}: {cause}";

    public static string MembersFailed(string address, string cause) => $"Collector에게서 목록을 받지 못했습니다: {address}: {cause}";

    public static string MembersReceived(string address, IReadOnlyList<string> members) =>
        $"Collector에게서 목록을 받았습니다: {address} 실행 중 {Count(members.Count)}개 ({string.Join(", ", members)})";

    public static string SentLogDiskLimit(string path) =>
        $"디스크 사용률이 90%에 이르러 보낸 이벤트 기록을 쓰지 않습니다: {path}";

    public static string SentLogFailed(string path, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return $"보낸 이벤트 기록을 쓰지 못했습니다: {path} ({exception.GetType().Name})";
    }

    /// <summary>L413. position은 1부터 센다.</summary>
    public static string MemberSkipped(int position, string nodeId, string cause) =>
        $"형식이 잘못된 Collector 구성원을 건너뜁니다: {Count(position)}번째 (node_id {CollectorCause.Tidy(nodeId)}): {cause}";

    private static string Tally(CollectorStreamTally tally) =>
        $"보냄 {Count(tally.Written)}, 받음 {Count(tally.Accepted)}, 실패 {Count(tally.Failed)}";

    private static string Count(long value) => value.ToString(CultureInfo.InvariantCulture);
}
