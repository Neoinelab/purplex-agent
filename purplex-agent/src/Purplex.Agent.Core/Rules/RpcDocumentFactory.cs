using System.Globalization;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 규칙 파일 바이트를 RPC 문서로 바꾼다. 검증·정규화는 purplex-rules.dll이 하고 여기서는 결과를 잇고 크기를 본다.
/// LDAP과 달리 함수 위치나 후킹 설정이 없으므로 정규화 바이트가 곧 문서다. 어느 단계든 실패하면 문서를 만들지 않는다.
/// </summary>
public sealed class RpcDocumentFactory
{
    private readonly RuleNormalizationPipeline _pipeline;

    public RpcDocumentFactory(RuleNormalizationPipeline pipeline)
    {
        _pipeline = pipeline;
    }

    public RpcDocumentOutcome Create(RuleFileContent file)
    {
        try
        {
            return CreateChecked(file);
        }
        catch (RulesLibraryException exception)
        {
            return RpcDocumentOutcome.Failure([exception.Message]);
        }
    }

    private RpcDocumentOutcome CreateChecked(RuleFileContent file)
    {
        var normalized = _pipeline.Run(file.Bytes.Span, RuleKind.RpcRuleSet, file.Modified);
        if (!normalized.Accepted)
        {
            return RpcDocumentOutcome.Failure(normalized.Errors);
        }

        // 공유 메모리 칸 크기를 넘으면 쓰기 단계에서 LDAP 문구로 거부되므로, RPC 문구로 먼저 막는다.
        var size = normalized.CanonicalBytes.Length;
        if (size > SharedRuleLayout.SlotCapacity)
        {
            var text = size.ToString(CultureInfo.InvariantCulture);
            return RpcDocumentOutcome.Failure([$"RPC 규칙 문서: 크기가 상한 {SharedRuleLayout.SlotCapacity}바이트를 넘었습니다 ({text}바이트)"]);
        }

        var hash = normalized.Hash.ToString("x16", CultureInfo.InvariantCulture);
        var document = new RpcDocument(normalized.CanonicalBytes, hash, normalized.Summary.RuleCount)
        {
            Version = normalized.Summary.Version,
            UpdatedAt = normalized.Summary.UpdatedAt,
        };
        return new RpcDocumentOutcome(document, []);
    }
}
