namespace Purplex.Agent.Core.InstallSetup;

public enum SetupInputSource
{
    Property,
    Registry,
    Default,
}

/// <summary>설치 입력값 하나의 합친 값(INS-003 BR-39). <paramref name="Value"/>가 null이면 "주지 않음"이다.</summary>
public sealed record SetupInput(string? Value, SetupInputSource Source);

/// <summary>기억할 값의 변경 하나(INS-003 BR-43). <paramref name="Value"/>가 null이면 그 이름을 지운다.</summary>
public sealed record StoredInputChange(string Name, string? Value);

/// <summary>합친 입력값 7개와 그 과정에서 나온 기록 줄.</summary>
internal sealed record MergedSetupInputs(IReadOnlyDictionary<string, SetupInput> Inputs, IReadOnlyList<string> Lines);
