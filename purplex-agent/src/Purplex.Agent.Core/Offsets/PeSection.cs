namespace Purplex.Agent.Core.Offsets;

/// <summary>PE 섹션 표의 한 줄. RVA를 파일 위치로 바꾸고 실행 가능 여부를 가리는 데 쓴다.</summary>
internal sealed record PeSection(uint VirtualAddress, uint VirtualSize, uint RawSize, uint RawOffset, uint Flags)
{
    private const uint ExecutableFlag = 0x20000000;

    public bool IsExecutable => (Flags & ExecutableFlag) != 0;

    public PeRange MemoryRange => new(VirtualAddress, VirtualAddress + VirtualSize);

    public bool TryMapToFile(uint rva, out long fileOffset)
    {
        var length = Math.Max(VirtualSize, RawSize);
        var inside = rva >= VirtualAddress && rva - VirtualAddress < length;
        fileOffset = inside ? RawOffset + (long)(rva - VirtualAddress) : -1;
        return inside;
    }
}
