using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>보호 시작 경로를 띄우기 전에 시작 때 한 번 남기는 경고와 토큰 읽기를 끝낸다(BR-12·BR-13·BR-62).</summary>
public sealed class PortalPreparation : IHostedService
{
    private readonly PortalCredential _credential;
    private readonly PortalOptions _options;
    private readonly PortalLogger _log;

    public PortalPreparation(PortalCredential credential, PortalOptions options, PortalLogger log)
    {
        _credential = credential;
        _options = options;
        _log = log;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_options.TlsSetting != _options.UsesTls)
        {
            _log.Warn(PortalLogText.TlsMismatch(_options.TlsSetting, _options.UsesTls));
        }

        if (!_options.UsesTls)
        {
            _log.Warn(PortalLogText.PlainHttp);
        }
        else if (_options.InsecureSkipVerify)
        {
            _log.Warn(PortalLogText.InsecureSkipVerify);
        }

        _credential.Load();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
