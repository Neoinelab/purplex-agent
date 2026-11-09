namespace Purplex.Agent.Core.Offsets;

/// <summary>찾을 이름 하나와 그 이름을 찾았을 때 정해지는 버전 표시 값(없으면 null).</summary>
public sealed record SymbolCandidate(string Name, uint? Version = null);

/// <summary>후킹 설정 문서의 함수 키 하나와 그 후보들. <see cref="VersionKey"/>가 있으면 찾은 후보가 그 표시 값을 정한다(BR-9).</summary>
public sealed record FunctionTarget(string Key, IReadOnlyList<SymbolCandidate> Candidates, string? VersionKey = null);
