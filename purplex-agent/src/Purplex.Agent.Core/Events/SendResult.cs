namespace Purplex.Agent.Core.Events;

/// <summary>전송 결과 세 가지(COLL-001 BR-65). 다시 보낼 수 있음만 PIPE-001이 WAL에 쓴다(BR-66).</summary>
public enum SendResultKind
{
    Sent,
    Retryable,
    Unsendable,
}

/// <summary>Cause는 보냄이면 null, 아니면 원인 글자(C1~C10 또는 크기 초과)다.</summary>
public sealed record SendResult(SendResultKind Kind, string? Cause)
{
    public static SendResult Sent { get; } = new(SendResultKind.Sent, null);

    public static SendResult Retryable(string cause) => new(SendResultKind.Retryable, cause);

    public static SendResult Unsendable(string cause) => new(SendResultKind.Unsendable, cause);
}
