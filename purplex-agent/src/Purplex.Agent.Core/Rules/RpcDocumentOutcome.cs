namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 파일 바이트를 RPC 문서로 바꾼 결과. 실패하면 <see cref="Document"/>는 null이다.</summary>
public sealed record RpcDocumentOutcome(RpcDocument? Document, IReadOnlyList<string> Errors)
{
    public static RpcDocumentOutcome Failure(IReadOnlyList<string> errors) => new(null, errors);
}
