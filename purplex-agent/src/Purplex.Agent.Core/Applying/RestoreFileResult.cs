namespace Purplex.Agent.Core.Applying;

/// <summary>규칙 파일 복원 결과. Bytes는 복원한 내용이라 감시 기준(마지막 처리 바이트)으로 쓴다.</summary>
public sealed record RestoreFileResult(bool Restored, ReadOnlyMemory<byte> Bytes);
