namespace Purplex.Agent.Core.Rules;

/// <summary>마지막으로 처리한 규칙 파일 내용. 시간이 아니라 내용으로 비교해 에이전트 자신의 저장을 편집으로 다시 처리하지 않게 한다(BR-54).</summary>
public sealed class RuleFileBaseline
{
    private readonly object _gate = new();
    private byte[]? _bytes;

    public void Update(ReadOnlyMemory<byte> bytes)
    {
        var copy = bytes.ToArray();
        lock (_gate)
        {
            _bytes = copy;
        }
    }

    /// <summary>
    /// 시작 경로가 첫 문서를 쓴 뒤 기준을 정한다(LDAP-002 BR-25). 규칙 파일로 만든 문서를 쓰는 데 성공했을 때만
    /// 그 문서를 만든 파일 바이트를 기준으로 삼는다. .bak이나 빈 규칙은 기준을 두지 않아야 운영자가 .bak 내용을 규칙 파일에 복사해도 처리된다.
    /// </summary>
    public void RecordStartup(StartupRuleSelection selection, bool written)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (written && selection.Source == StartupRuleSource.RulesFile && selection.FileBytes is { } bytes)
        {
            Update(bytes);
        }
    }

    public bool Matches(ReadOnlySpan<byte> bytes)
    {
        lock (_gate)
        {
            return _bytes is not null && bytes.SequenceEqual(_bytes);
        }
    }
}
