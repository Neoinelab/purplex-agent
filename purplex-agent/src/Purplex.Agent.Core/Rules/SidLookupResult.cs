namespace Purplex.Agent.Core.Rules;

/// <summary>조회 결과. <see cref="Sid"/>는 성공일 때만 있다.</summary>
public sealed record SidLookupResult(SidLookupStatus Status, string? Sid);
