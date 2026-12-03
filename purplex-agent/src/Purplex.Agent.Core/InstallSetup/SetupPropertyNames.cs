namespace Purplex.Agent.Core.InstallSetup;

/// <summary>MSI 속성 이름 9개(BR-1). 순서가 오류 줄 순서를 정한다.</summary>
public static class SetupPropertyNames
{
    public const string ServerPortalUrl = "SERVER_PORTAL_URL";
    public const string ProtectionMode = "PROTECTION_MODE";
    public const string AgentProfile = "AGENT_PROFILE";
    public const string AgentId = "AGENT_ID";
    public const string UseTls = "USE_TLS";
    public const string GrpcTls = "GRPC_TLS";
    public const string TlsCertDir = "TLS_CERT_DIR";
    public const string RunOffsetExtraction = "RUN_OFFSET_EXTRACTION";
    public const string PortalToken = "PORTAL_TOKEN";

    public static IReadOnlyList<string> All { get; } =
    [
        ServerPortalUrl, ProtectionMode, AgentProfile, AgentId, UseTls,
        GrpcTls, TlsCertDir, RunOffsetExtraction, PortalToken,
    ];
}
