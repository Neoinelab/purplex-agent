namespace Purplex.Agent.Core.InstallSetup;

/// <summary>인수 검증 결과와 실행할 쓰기 단계. 파일·콘솔을 건드리지 않고 만든다.</summary>
public sealed record SetupPlan
{
    public const int UsageErrorCode = 2;
    public const int InvalidValueCode = 1;

    public required int ExitCode { get; init; }

    public IReadOnlyList<string> ErrorLines { get; init; } = [];

    public IReadOnlyList<string> Steps { get; init; } = [];

    public SetupOptions? Options { get; init; }

    /// <summary>TLS_CERT_DIR이 비었을 때만 만들 기본 인증서 폴더다. 운영자 폴더는 건드리지 않는다.</summary>
    public string? CertificateFolderToCreate { get; init; }

    public static SetupPlan Usage(string line) =>
        new() { ExitCode = UsageErrorCode, ErrorLines = [line] };

    public static SetupPlan Invalid(IReadOnlyList<string> errors) =>
        new() { ExitCode = InvalidValueCode, ErrorLines = errors };
}
