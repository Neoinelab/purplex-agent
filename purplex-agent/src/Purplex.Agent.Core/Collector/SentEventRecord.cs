using System.Globalization;

namespace Purplex.Agent.Core.Collector;

/// <summary>보낸 이벤트 기록 한 줄의 값(COLL-001 BR-71). 이벤트 내용은 담지 않는다(FR-LOG-05, Q16).</summary>
public sealed record SentEventRecord(DateTimeOffset SentAt, CollectorChannel Channel, string MessageId, string EventType, string NodeAddress);

/// <summary>보낸 이벤트 기록 포트(Infrastructure가 구현). Add는 던지지 않고 보내기를 기다리게 하지 않는다(BR-72).</summary>
public interface ISentEventLog
{
    void Add(SentEventRecord record);
}

/// <summary>기록 파일의 줄과 파일 이름 형식(BR-70·BR-71). 파일 쓰기는 Infrastructure가 한다.</summary>
public static class SentEventLine
{
    /// <summary>끝에 LF 하나를 붙인 한 줄. raw라 message_id가 비었으면 "-"를 쓴다.</summary>
    public static string Format(SentEventRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var sentAt = record.SentAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var messageId = record.MessageId.Length == 0 ? "-" : record.MessageId;
        return $"{sentAt}\t{messageId}\t{record.EventType}\t{record.NodeAddress}\n";
    }

    /// <summary>ldap-sent-YYYYMMDD.log 또는 rpc-sent-YYYYMMDD.log. 날짜는 주 로그와 같은 로컬 날짜다(AGT-001 BR-31).</summary>
    public static string FileName(CollectorChannel channel, DateTime localDate)
    {
        var prefix = channel == CollectorChannel.Ldap ? "ldap" : "rpc";
        return $"{prefix}-sent-{localDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log";
    }
}
