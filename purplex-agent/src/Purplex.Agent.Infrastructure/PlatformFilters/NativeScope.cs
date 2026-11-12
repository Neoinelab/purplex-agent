using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows 호출에 넘길 비관리 메모리를 모아 두었다가 한 번에 돌려준다. 호출이 끝나면 Windows가 값을 복사해 가므로 그 뒤에 해제해도 된다.</summary>
internal sealed unsafe class NativeScope : IDisposable
{
    private readonly List<nint> _blocks = [];

    public nint Allocate(int bytes)
    {
        var block = (nint)NativeMemory.AllocZeroed((nuint)bytes);
        _blocks.Add(block);
        return block;
    }

    public nint Store<T>(T value)
        where T : unmanaged
    {
        var block = Allocate(sizeof(T));
        *(T*)block = value;
        return block;
    }

    public nint StoreBytes(ReadOnlySpan<byte> bytes)
    {
        var block = Allocate(Math.Max(bytes.Length, 1));
        bytes.CopyTo(new Span<byte>((void*)block, bytes.Length));
        return block;
    }

    public nint StoreText(string text) => StoreBytes(System.Text.Encoding.Unicode.GetBytes(text + "\0"));

    public void Dispose()
    {
        foreach (var block in _blocks)
        {
            NativeMemory.Free((void*)block);
        }

        _blocks.Clear();
    }
}
