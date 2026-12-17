using System.Globalization;
using System.Text;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>4.3절 조회 응답 문구(M17~M20, BR-31·BR-32).</summary>
public static partial class RuleResponses
{
    private const int ItemLimit = 100;

    private static readonly UTF8Encoding Utf8 = new(false);
    private static ReadOnlySpan<byte> Bom => [0xEF, 0xBB, 0xBF];

    /// <summary>M17. 파일 글자 그대로(맨 앞 BOM만 뺌), 요약에 version이 없으면 null.</summary>
    public static RuleResponse Pulled(RulePullInput input) => PullBody(input, string.Empty);

    /// <summary>M18. 검증을 통과하지 못한 파일도 내용 그대로 돌려주고 ruleUpdated는 false이다.</summary>
    public static RuleResponse PullInvalid(RulePullInput input, int errorCount)
    {
        var message = input.UserSidFailure ?? $"규칙 파일이 검증을 통과하지 못했습니다 (오류 {errorCount.ToString(CultureInfo.InvariantCulture)}개)";
        return PullBody(input with { Summary = null, RuleUpdated = false, ApplyFailure = message, NotInjected = [] }, message) is var response && response.Pull is { } pull
            ? response with { Pull = pull with { NotInjected = [.. input.NotInjected.OrderBy(item => item.ProcessId).Take(ItemLimit)] } }
            : response;
    }

    public static RuleResponse PullMissing(string path) => Plain(false, $"규칙 파일이 없습니다: {path}");

    public static RuleResponse PullUnreadable(string path, string exceptionType) =>
        Plain(false, $"규칙 파일을 읽지 못했습니다: {path} ({exceptionType})");

    private static RuleResponse PullBody(RulePullInput input, string message)
    {
        ArgumentNullException.ThrowIfNull(input);
        // 파일을 직접 고치면서 metadata.updatedAt을 그대로 둔 경우에도 고친 시각이 보이게 늦은 쪽을 쓴다.
        var time = input.Summary?.UpdatedAt is { } written && written > input.FileModified ? written : input.FileModified;
        var text = Utf8.GetString(WithoutBom(input.FileBytes.Span));
        // 잘라 낸 항목까지 세어야 하므로 ruleUpdated는 자르기 전의 목록으로 정한다.
        var updated = input.RuleUpdated && input.NotInjected.Count == 0 && input.UserSidFailure is null;
        var fields = new RulePullFields(text, input.Summary?.Version, PortalTimestamp.StartedAt(time), updated)
        {
            Message = RuleUpdateMessage.Of(input, updated),
            NotInjected = [.. input.NotInjected.OrderBy(item => item.ProcessId).Take(ItemLimit)],
        };
        return new RuleResponse(true, message, NoErrors) { Pull = fields };
    }

    private static ReadOnlySpan<byte> WithoutBom(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith(Bom) ? bytes[Bom.Length..] : bytes;
}
