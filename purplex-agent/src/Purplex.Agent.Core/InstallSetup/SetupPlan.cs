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

    /// <summary>설치 입력값 7개의 합친 값과 출처(INS-003 BR-39). 사용 오류면 비어 있다.</summary>
    public IReadOnlyDictionary<string, SetupInput> Inputs { get; init; } = new Dictionary<string, SetupInput>();

    /// <summary>이전 입력값 단계의 기록 줄(INS-003 BR-41·BR-42).</summary>
    public IReadOnlyList<string> PreviousInputLines { get; init; } = [];

    /// <summary>기억할 값의 변경(INS-003 BR-43). 검증에 실패하면 비어 있다.</summary>
    public IReadOnlyList<StoredInputChange> InputStorage { get; init; } = [];

    /// <summary>TLS_CERT_DIR이 비었을 때만 만들 기본 인증서 폴더다. 운영자 폴더는 건드리지 않는다.</summary>
    public string? CertificateFolderToCreate { get; init; }

    public static SetupPlan Usage(string line) =>
        new() { ExitCode = UsageErrorCode, ErrorLines = [line] };

    public static SetupPlan Invalid(IReadOnlyList<string> errors) =>
        new() { ExitCode = InvalidValueCode, ErrorLines = errors };
}
