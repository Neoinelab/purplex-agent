using System.Globalization;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>RPC 규칙 파일을 읽어 <c>purplex-rules.dll</c> 파이프라인으로 검증·정규화한다(RPC-006 BR-13). 파일 수정 시각이 규칙의 기본 갱신 시각이 된다.</summary>
public sealed class PlatformFilterDocumentLoader
{
    private readonly IPlatformFilterFile _file;
    private readonly RuleNormalizationPipeline _pipeline;

    public PlatformFilterDocumentLoader(IPlatformFilterFile file, RuleNormalizationPipeline pipeline)
    {
        _file = file;
        _pipeline = pipeline;
    }

    public PlatformFileLoad Load()
    {
        RuleFileContent content;
        try
        {
            content = _file.Read();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return PlatformFileLoad.Missing();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return PlatformFileLoad.Unreadable(exception.Message);
        }

        var result = _pipeline.Run(content.Bytes.Span, RuleKind.RpcRuleSet, content.Modified);
        return result.Accepted
            ? PlatformFileLoad.Loaded(content.Bytes, result.CanonicalBytes, result.Hash.ToString("x16", CultureInfo.InvariantCulture))
            : PlatformFileLoad.Invalid(result.Errors);
    }
}
