namespace Purplex.Agent.Core.SharedMemory;

/// <summary>칸 정보의 문서 해시(FNV-1a 64). 읽는 쪽 DLL이 같은 식으로 다시 계산해 비교한다.</summary>
public static class Fnv1a64
{
    private const ulong OffsetBasis = 0xcbf29ce484222325UL;
    private const ulong Prime = 0x100000001b3UL;

    public static ulong Compute(ReadOnlySpan<byte> bytes)
    {
        var hash = OffsetBasis;
        foreach (var value in bytes)
        {
            hash = (hash ^ value) * Prime;
        }

        return hash;
    }
}
