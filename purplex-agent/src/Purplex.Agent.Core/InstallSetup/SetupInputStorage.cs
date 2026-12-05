namespace Purplex.Agent.Core.InstallSetup;

/// <summary>검증을 마친 옵션을 기억할 표기로 바꾼다(INS-003 BR-43).</summary>
internal static class SetupInputStorage
{
    // 기본값은 저장하지 않는다. 다음 버전에서 기본값이 바뀌면 새 기본값을 따라야 한다.
    public static IReadOnlyList<StoredInputChange> Plan(SetupOptions options, IReadOnlyDictionary<string, SetupInput> inputs) =>
        SetupInputMerger.Names
            .Select(name => new StoredInputChange(name, inputs[name].Source == SetupInputSource.Default ? null : Canonical(name, options)))
            .ToList();

    private static string? Canonical(string name, SetupOptions options) => name switch
    {
        SetupPropertyNames.ServerPortalUrl => options.ServerPortalUrl,
        SetupPropertyNames.ProtectionMode => options.ProtectionMode,
        SetupPropertyNames.AgentProfile => options.AgentProfile,
        SetupPropertyNames.AgentId => options.AgentId,
        SetupPropertyNames.UseTls => Switch(options.UseTls),
        SetupPropertyNames.GrpcTls => Switch(options.GrpcTls),
        SetupPropertyNames.TlsCertDir => options.CertificateDirectory,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "기억하지 않는 설치 입력값입니다."),
    };

    private static string? Switch(bool? value) => value is { } flag ? (flag ? "1" : "0") : null;
}
