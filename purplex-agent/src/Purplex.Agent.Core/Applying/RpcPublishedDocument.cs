namespace Purplex.Agent.Core.Applying;

/// <summary>RPC 공유 메모리에 쓰는 데 성공한 문서. 적용 보고가 이 값과 같은지로 적용 여부를 판단한다(RPC-001 BR-49).</summary>
public sealed record RpcPublishedDocument(ulong Sequence, string Hash, int RuleCount);
