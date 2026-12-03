namespace Purplex.Agent.Core.InstallSetup;

/// <summary>검증과 정규화를 마친 설치 옵션. null은 "주지 않음"이다.</summary>
public sealed record SetupOptions
{
    public string? ServerPortalUrl { get; init; }

    /// <summary>표준 표기(Ldap, Rpc, Both).</summary>
    public string? ProtectionMode { get; init; }

    public required string AgentProfile { get; init; }

    public string? AgentId { get; init; }

    public bool? UseTls { get; init; }

    public bool? GrpcTls { get; init; }

    public required string CertificateDirectory { get; init; }

    public bool RunOffsetExtraction { get; init; }

    public string? PortalToken { get; init; }

    /// <summary>자동 출력에 토큰이 새지 않게 값을 싣지 않는다(NFR-04).</summary>
    public override string ToString() => nameof(SetupOptions);
}
