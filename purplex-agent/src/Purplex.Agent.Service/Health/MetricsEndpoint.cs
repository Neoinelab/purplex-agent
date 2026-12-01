using System.Globalization;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Health;

/// <summary>
/// 호스트 시작 때 지표 주소를 한 번 연다(HEALTH-001 BR-44·BR-45·BR-49). MetricsPort가 0이면 열지 않고, 열지 못하면 경고만 남기고 다시 시도하지 않는다.
/// 상태 사유는 켜지 않고 서비스와 판정은 계속한다.
/// </summary>
public sealed class MetricsEndpoint
{
    private readonly IMetricsListener _listener;
    private readonly AgentSettings _settings;
    private readonly IAgentLog _log;

    public MetricsEndpoint(IMetricsListener listener, AgentSettings settings, IAgentLog log)
    {
        _listener = listener;
        _settings = settings;
        _log = log;
    }

    public void Start()
    {
        var port = _settings.MetricsPort;
        if (port == 0)
        {
            _log.Information("지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)");
            return;
        }

        var address = $"http://localhost:{port.ToString(CultureInfo.InvariantCulture)}/metrics";
        try
        {
            _listener.Start(port);
            _log.Information($"지표 HTTP 주소를 열었습니다: {address}");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 지표는 보호와 이벤트 처리에 영향을 주면 안 되므로 어떤 열기 실패도 서비스를 멈추지 않는다.
            _log.Warning($"지표 HTTP 주소를 열지 못했습니다: {address} ({exception.GetType().Name})");
        }
    }

    public ValueTask StopAsync() => _listener.DisposeAsync();
}
