namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>선적재 REST 요청. Accept는 "application/json"이 기본이다.</summary>
public sealed record RuleExportRequest(string Url)
{
    public string? Authorization { get; init; }

    public bool InsecureSkipVerify { get; init; }

    public byte[]? PrivateCaCertificate { get; init; }

    public string Accept { get; init; } = "application/json";
}

/// <summary>응답. Body는 호출한 쪽이 읽고 닫는다(최대 1,048,577바이트만 읽는다, BR-40).</summary>
public sealed class RuleExportResponse : IDisposable
{
    public RuleExportResponse(int statusCode, string? contentType, Stream body)
    {
        StatusCode = statusCode;
        ContentType = contentType;
        Body = body;
    }

    public int StatusCode { get; }

    public string? ContentType { get; }

    public Stream Body { get; }

    public void Dispose() => Body.Dispose();
}

/// <summary>선적재 REST 포트. 연결·TLS·HTTP 실패는 예외로, 10,000ms 제한은 호출한 쪽의 취소 토큰으로 알린다.</summary>
public interface IRuleExportSource
{
    Task<RuleExportResponse> GetAsync(RuleExportRequest request, CancellationToken cancellationToken);
}
