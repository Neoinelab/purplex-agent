using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Communication.Portal;

/// <summary>선적재 REST 어댑터(PORTAL-002 BR-37). 본문은 스트림으로 돌려주고, 스트림을 닫으면 응답과 연결도 닫힌다.</summary>
public sealed class HttpRuleExportSource : IRuleExportSource
{
    public async Task<RuleExportResponse> GetAsync(RuleExportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var http = new RestHttp(request.Url, request.InsecureSkipVerify, request.PrivateCaCertificate);
        try
        {
            var response = await http.GetAsync(request.Url, new RestHeaders(request.Authorization, request.Accept), cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var contentType = response.Content.Headers.ContentType?.ToString();
            return new RuleExportResponse((int)response.StatusCode, contentType, new OwnedStream(body, response, http));
        }
        catch
        {
            http.Dispose();
            throw;
        }
    }
}
