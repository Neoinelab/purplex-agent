using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;

namespace Purplex.Agent.Communication.Portal;

/// <summary>요청 헤더 두 가지.</summary>
internal sealed record RestHeaders(string? Authorization, string Accept);

/// <summary>REST GET 하나를 보내는 공용 부분. 헤더(Authorization·Accept)와 인증서 검증 콜백만 다르다. 응답은 헤더를 읽은 뒤 본문을 스트림으로 돌려준다.</summary>
internal sealed class RestHttp : IDisposable
{
    private readonly HttpClient _client;
    private readonly X509Certificate2? _privateCa;

    public RestHttp(string url, bool insecureSkipVerify, byte[]? privateCa)
    {
        _privateCa = privateCa is null ? null : new X509Certificate2(privateCa);
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        handler.SslOptions.RemoteCertificateValidationCallback = RestCertificate.Create(url, insecureSkipVerify, _privateCa);
        _client = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<HttpResponseMessage> GetAsync(string url, RestHeaders headers, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, url);
        if (headers.Authorization is not null)
        {
            message.Headers.TryAddWithoutValidation("Authorization", headers.Authorization);
        }

        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(headers.Accept));
        return await _client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _client.Dispose();
        _privateCa?.Dispose();
    }
}
