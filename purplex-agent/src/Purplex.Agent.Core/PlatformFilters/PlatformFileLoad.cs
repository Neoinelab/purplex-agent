namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>필터 파일을 읽고 정규화한 결과의 종류.</summary>
public enum PlatformFileState
{
    Missing,
    Unreadable,
    Invalid,
    Loaded,
}

/// <summary>필터 파일 읽기·정규화 결과. 종류마다 쓰는 값이 다르다.</summary>
public sealed record PlatformFileLoad
{
    private PlatformFileLoad(PlatformFileState state)
    {
        State = state;
    }

    public PlatformFileState State { get; }

    /// <summary>읽지 못한 이유(예외 메시지).</summary>
    public string Message { get; private init; } = string.Empty;

    /// <summary>검증·정규화 오류 목록.</summary>
    public IReadOnlyList<string> Errors { get; private init; } = [];

    /// <summary>원래 파일 바이트. 비교 기준이다.</summary>
    public ReadOnlyMemory<byte> FileBytes { get; private init; }

    /// <summary>정규화된 문서. 이 바이트에서만 계획을 만든다(BR-2).</summary>
    public ReadOnlyMemory<byte> CanonicalBytes { get; private init; }

    /// <summary>정규화 문서의 해시 글자(16자리 소문자 16진수).</summary>
    public string Hash { get; private init; } = string.Empty;

    public static PlatformFileLoad Missing() => new(PlatformFileState.Missing);

    public static PlatformFileLoad Unreadable(string message) => new(PlatformFileState.Unreadable) { Message = message };

    public static PlatformFileLoad Invalid(IReadOnlyList<string> errors) => new(PlatformFileState.Invalid) { Errors = errors };

    public static PlatformFileLoad Loaded(ReadOnlyMemory<byte> fileBytes, ReadOnlyMemory<byte> canonicalBytes, string hash) =>
        new(PlatformFileState.Loaded) { FileBytes = fileBytes, CanonicalBytes = canonicalBytes, Hash = hash };
}
