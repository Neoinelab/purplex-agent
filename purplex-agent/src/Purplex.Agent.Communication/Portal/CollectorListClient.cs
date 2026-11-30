using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Communication.Portal;

/// <summary>Collector 목록 REST 어댑터(PORTAL-003 BR-44). 본문은 상한 1,048,576바이트보다 1바이트 많이까지만 읽어 넘긴다(BR-47).</summary>
public sealed class CollectorListClient : ICollectorListClient
{
    private const int ReadLimit = 1_048_577;
    private const int ChunkBytes = 16 * 1024;

    public async Task<CollectorListResponse> GetAsync(CollectorListRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var http = new RestHttp(request.Url, request.InsecureSkipVerify, request.PrivateCaCertificate);
        using var response = await http.GetAsync(request.Url, new RestHeaders(request.Authorization, request.Accept), cancellationToken).ConfigureAwait(false);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var memory = new MemoryStream();
        var buffer = new byte[ChunkBytes];
        while (memory.Length < ReadLimit)
        {
            var want = (int)Math.Min(buffer.Length, ReadLimit - memory.Length);
            var read = await body.ReadAsync(buffer.AsMemory(0, want), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            memory.Write(buffer, 0, read);
        }

        return new CollectorListResponse((int)response.StatusCode, memory.ToArray());
    }
}
