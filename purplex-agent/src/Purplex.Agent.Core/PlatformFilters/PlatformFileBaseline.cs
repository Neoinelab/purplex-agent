namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 마지막으로 처리에 성공한 파일 상태(BR-25): 내용 또는 "파일 없음". 실패한 처리는 기준을 바꾸지 않는다.
/// 호출하는 처리기의 잠금 안에서만 쓴다.
/// </summary>
public sealed class PlatformFileBaseline
{
    private byte[]? _bytes;
    private bool _missing;

    public bool MatchesMissing => _missing;

    public bool Matches(ReadOnlySpan<byte> bytes) => _bytes is not null && bytes.SequenceEqual(_bytes);

    public void RecordBytes(ReadOnlyMemory<byte> bytes)
    {
        _bytes = bytes.ToArray();
        _missing = false;
    }

    public void RecordMissing()
    {
        _bytes = null;
        _missing = true;
    }
}
