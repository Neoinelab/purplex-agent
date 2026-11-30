namespace Purplex.Agent.Core.Portal.Collectors;

public sealed record CollectorNode(string Id, string Ip, int GrpcPort);

/// <summary>BR-44. 기준 주소 끝의 /는 떼고 목록 경로를 붙인다.</summary>
public static class CollectorListUrl
{
    public static string From(string serverPortalUrl)
    {
        ArgumentNullException.ThrowIfNull(serverPortalUrl);
        return serverPortalUrl.TrimEnd('/') + "/api/cluster/collectors/running";
    }
}

public sealed record CollectorListRequest
{
    public required string Url { get; init; }

    public string? Authorization { get; init; }

    public string Accept { get; init; } = "application/json";

    public bool InsecureSkipVerify { get; init; }

    public byte[]? PrivateCaCertificate { get; init; }
}

public sealed record CollectorListResponse(int StatusCode, byte[] Body);

/// <summary>시간 제한(5000ms)은 부르는 쪽 토큰이 정한다. 어댑터는 본문을 1,048,577바이트까지만 읽는다.</summary>
public interface ICollectorListClient
{
    Task<CollectorListResponse> GetAsync(CollectorListRequest request, CancellationToken cancellationToken);
}
