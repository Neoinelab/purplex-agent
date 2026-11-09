namespace Purplex.Agent.Core.Rules;

/// <summary>읽은 규칙 파일의 바이트와 수정 시각. 수정 시각은 규칙의 기본 갱신 시각이 된다(BR-60).</summary>
public sealed record RuleFileContent(ReadOnlyMemory<byte> Bytes, DateTimeOffset Modified);
