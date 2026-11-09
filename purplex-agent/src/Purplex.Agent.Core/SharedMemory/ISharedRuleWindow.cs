namespace Purplex.Agent.Core.SharedMemory;

/// <summary>공유 메모리 한 덩어리를 바이트 구간으로 보는 포트. 실제 매핑은 바깥 프로젝트가 맡는다.</summary>
public interface ISharedRuleWindow
{
    string Name { get; }

    int Length { get; }

    void Read(int offset, Span<byte> destination);

    void Write(int offset, ReadOnlySpan<byte> source);

    ulong ReadSequence();

    /// <summary>일련번호를 한 번에 통째로 공개한다. 읽는 쪽이 이 값으로 문서를 믿기 때문에 다른 쓰기와 분리했다.</summary>
    void PublishSequence(ulong sequence);
}
