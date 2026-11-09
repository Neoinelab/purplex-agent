using Purplex.Agent.Communication.Native;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Communication.SharedMemory;

/// <summary>매핑된 공유 메모리를 바이트 구간으로 보여 준다. 일련번호는 8바이트 정렬 주소에 한 번에 읽고 쓴다(BR-2, 4.1절).</summary>
internal sealed class MappedRuleWindow : ISharedRuleWindow, IDisposable
{
    private readonly MappedViewHandle _view;

    public MappedRuleWindow(string name, MappedViewHandle view)
    {
        Name = name;
        _view = view;
    }

    public string Name { get; }

    public int Length => SharedRuleLayout.TotalSize;

    public void Read(int offset, Span<byte> destination) => _view.ReadSpan((ulong)offset, destination);

    public void Write(int offset, ReadOnlySpan<byte> source) => _view.WriteSpan((ulong)offset, source);

    public unsafe ulong ReadSequence()
    {
        byte* pointer = null;
        _view.AcquirePointer(ref pointer);
        try
        {
            return Volatile.Read(ref *(ulong*)(pointer + SharedRuleLayout.SequenceOffset));
        }
        finally
        {
            _view.ReleasePointer();
        }
    }

    /// <summary>Volatile.Write는 앞선 쓰기(문서, 칸 정보)가 끝난 뒤에 보이게 하는 순서를 지킨다.</summary>
    public unsafe void PublishSequence(ulong sequence)
    {
        byte* pointer = null;
        _view.AcquirePointer(ref pointer);
        try
        {
            Volatile.Write(ref *(ulong*)(pointer + SharedRuleLayout.SequenceOffset), sequence);
        }
        finally
        {
            _view.ReleasePointer();
        }
    }

    public void Dispose() => _view.Dispose();
}
