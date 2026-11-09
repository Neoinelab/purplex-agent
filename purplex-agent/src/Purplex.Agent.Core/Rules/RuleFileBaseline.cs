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

    public bool Matches(ReadOnlySpan<byte> bytes)
    {
        lock (_gate)
        {
            return _bytes is not null && bytes.SequenceEqual(_bytes);
        }
    }
}
