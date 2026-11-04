namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>위반 하나. Key만 KnownDebt와 비교하고 Detail은 사람이 읽을 설명이다(HAR-001 2절).</summary>
internal sealed record Violation(string Key, string? Detail = null);
