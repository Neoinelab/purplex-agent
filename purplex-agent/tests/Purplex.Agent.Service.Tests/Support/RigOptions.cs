using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>호스트 시험이 정하는 실행 환경. <see cref="RealLoops"/>가 참이면 주기 처리와 consumer는 실제 구현을 가짜 시계 위에서 돌린다.</summary>
public sealed record RigOptions
{
    public int ProbeIntervalSec { get; init; } = 60;
    public IInjectionAttempt? InjectionAttempt { get; init; }
    public string Mode { get; init; } = "Both";

    public bool IsService { get; init; } = true;

    public string Account { get; init; } = "SYSTEM";

    public bool RealLoops { get; init; }

    public bool BlockFirstSend { get; init; }

    /// <summary>참이면 규칙 검증·정규화·SID 조회에 Fake를 끼우지 않고 실제 purplex-rules.dll을 쓴다(RPC-005 내장 필터 문서).</summary>
    public bool RealRules { get; init; }

    /// <summary>설정 키(Agent 구역 안의 이름)와 값. 환경 변수 계층으로 넣는다(PORTAL-001 시험).</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    /// <summary>모든 Fake 등록이 끝난 뒤 불러 등록을 더하거나 덮는다(PORTAL-001 시험의 포털 Fake).</summary>
    public Action<IServiceCollection>? Customize { get; init; }

    /// <summary>값이 있으면 호스트 로거에 이 받는 곳을 더하고 모든 수준을 받는다(디버그 로그를 보는 시험).</summary>
    public Serilog.Core.ILogEventSink? ExtraSink { get; init; }
}
