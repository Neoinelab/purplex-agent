using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>규칙 배포 시험이 정하는 환경. 파일 글자는 호스트를 시작하기 전에 규칙 폴더에 쓴다.</summary>
public sealed record PortalRulesOptions
{
    public string Mode { get; init; } = "Both";

    public bool IsService { get; init; } = true;

    public string Account { get; init; } = "SYSTEM";

    public string? LdapFile { get; init; }

    public byte[]? LdapFileBytes { get; init; }

    public string? RpcFile { get; init; }

    /// <summary>참이면 내장 필터 다시 처리를 가짜로 바꾸지 않고 운영 조립을 쓴다. Windows 필터 엔진은 여전히 가짜다.</summary>
    public bool RealPlatformFilters { get; init; }

    /// <summary>계정 조회 대역. 없으면 어떤 이름도 풀지 못한다.</summary>
    public ISidResolver? SidResolver { get; init; }

    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    public DateTimeOffset? StartAt { get; init; }

    /// <summary>참이면 시작 때 쓴 LDAP 문서를 DLL이 확인한 것으로 한다(시나리오의 "L0이 마지막 적용 문서이다").</summary>
    public bool ConfirmStartup { get; init; } = true;

    /// <summary>참이면 시작한 뒤 LDAP DLL이 파이프에 연결된 것으로 한다.</summary>
    public bool DllConnected { get; init; } = true;

    /// <summary>
    /// 참이면 연결한 DLL이 보호 시작(protection_added)도 알린다. 끄면 에이전트는 주입 뒤 보고를 기다리는 상황이 되어
    /// 조회에 LDAP 미적용 항목이 생긴다(PORTAL-004 BR-27의 3·5줄).
    /// </summary>
    public bool ReportProtection { get; init; } = true;

    /// <summary>값이 있으면 LSASS·RPC 주입 시도를 이 대역으로 바꾼다.</summary>
    public IInjectionAttempt? InjectionAttempt { get; init; }

    /// <summary>값이 있으면 LDAP 규칙 쓰기를 가짜 대신 실제 조립(장부 기록을 포함)으로 하되 이 프로필의 공유 메모리 이름을 쓴다. 시험용 이름이다.</summary>
    public ChannelProfile? LdapMemory { get; init; }

    /// <summary>값이 있으면 RPC 규칙 쓰기도 실제 조립으로 하고 이 프로필의 공유 메모리 이름을 쓴다.</summary>
    public ChannelProfile? RpcMemory { get; init; }
}
