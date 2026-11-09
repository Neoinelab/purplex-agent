using Purplex.Agent.Service.Bootstrap;
using Serilog;

namespace Purplex.Agent.Service.Hosting;

/// <summary>서비스 시작·종료 줄과 모르는 설정 키 경고(AGT-001 BR-28, BR-34, BR-35). 시작 함수가 로그 문구를 알 필요가 없게 모았다.</summary>
public sealed class AgentStartLog
{
    private readonly ILogger _log;
    private readonly LoadedSettings _loaded;

    public AgentStartLog(ILogger log, LoadedSettings loaded)
    {
        _log = log;
        _loaded = loaded;
    }

    public void Starting()
    {
        var settings = _loaded.Settings!;
        foreach (var key in _loaded.UnknownKeys)
        {
            _log.Warning("알 수 없는 설정 키를 무시합니다: {Key}", key);
        }

        _log.Information(
            "에이전트를 시작합니다 (에이전트 ID {AgentId}, 프로필 {Profile}, 보호 모드 {ProtectionMode})",
            settings.AgentId,
            _loaded.Profile?.ToString(),
            settings.ProtectionMode.ToString());
    }

    public void Stopping() => _log.Information("에이전트를 멈춥니다");
}
