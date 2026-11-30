namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>선적재 시도 한 번의 결과(분류 입력). Http의 bodyLength는 읽은 본문 바이트 수이다.</summary>
public sealed record RuleExportAttempt
{
    private RuleExportAttempt()
    {
    }

    internal RuleAttemptKind Kind { get; private init; }

    internal int StatusCode { get; private init; }

    internal string? ContentType { get; private init; }

    internal int BodyLength { get; private init; }

    internal Exception? Failure { get; private init; }

    public static RuleExportAttempt Http(int statusCode, string? contentType, int bodyLength) =>
        new() { Kind = RuleAttemptKind.Http, StatusCode = statusCode, ContentType = contentType, BodyLength = bodyLength };

    public static RuleExportAttempt TimedOut() => new() { Kind = RuleAttemptKind.TimedOut };

    public static RuleExportAttempt Failed(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return new RuleExportAttempt { Kind = RuleAttemptKind.Failed, Failure = exception };
    }
}

internal enum RuleAttemptKind
{
    Http,
    TimedOut,
    Failed,
}
