using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Offsets;

/// <summary>
/// 64비트 PE 파일 바이트에서 export 표를 읽는다(BR-7). 파일이 64비트 PE가 아니거나 구조가 깨졌으면
/// 아무것도 찾지 못한 <see cref="PeImage.Unreadable"/>을 돌려준다. forwarder 항목은 건너뛴다.
/// </summary>
public sealed class PeImageReader
{
    private const ushort Machine64 = 0x8664;
    private const ushort OptionalMagic64 = 0x20B;
    private const uint PeSignature = 0x00004550;
    private const int SectionSize = 40;
    private const int ExportDirectorySize = 40;

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "LDAP-002 테스트 계약이 new PeImageReader().Read(...) 모양을 정했다.")]
    public PeImage Read(ReadOnlySpan<byte> fileBytes)
    {
        try
        {
            return Parse(new PeBytes(fileBytes.ToArray()));
        }
        catch (PeFormatException)
        {
            return PeImage.Unreadable;
        }
    }

    /// <summary>파일 전체 없이 머리말만으로 빌드 정보를 읽는다(BR-100). 64비트 PE가 아니면 null이다.</summary>
    public static ImageBuild? ReadBuild(ReadOnlySpan<byte> headerBytes)
    {
        try
        {
            var bytes = new PeBytes(headerBytes.ToArray());
            return BuildAt(bytes, HeaderOffset(bytes));
        }
        catch (PeFormatException)
        {
            return null;
        }
    }

    private static ImageBuild BuildAt(PeBytes file, long header) =>
        new(file.U32(header + 8), file.U32(header + 24 + 56), file.U32(header + 24 + 64));

    private static long HeaderOffset(PeBytes file)
    {
        if (file.U16(0) != 0x5A4D)
        {
            throw new PeFormatException("MZ 머리말이 아닙니다");
        }

        var header = (long)file.U32(0x3C);
        var optional = header + 24;
        if (file.U32(header) != PeSignature || file.U16(header + 4) != Machine64 || file.U16(optional) != OptionalMagic64)
        {
            throw new PeFormatException("64비트 PE가 아닙니다");
        }

        return header;
    }

    private static PeImage Parse(PeBytes file)
    {
        var header = HeaderOffset(file);
        var optional = header + 24;
        var sections = ReadSections(file, header, optional);
        var build = BuildAt(file, header);
        var executable = sections.Where(section => section.IsExecutable).Select(section => section.MemoryRange).ToList();
        var exports = ReadExports(file, sections, optional);
        return new PeImage(exports, build.ImageSize, executable) { Build = build };
    }

    private static List<PeSection> ReadSections(PeBytes file, long header, long optional)
    {
        var count = file.U16(header + 6);
        var table = optional + file.U16(header + 20);
        var sections = new List<PeSection>(count);
        for (var index = 0; index < count; index++)
        {
            var at = table + (index * SectionSize);
            sections.Add(new PeSection(file.U32(at + 12), file.U32(at + 8), file.U32(at + 16), file.U32(at + 20), file.U32(at + 36)));
        }

        return sections;
    }

    private static Dictionary<string, uint> ReadExports(PeBytes file, List<PeSection> sections, long optional)
    {
        var exports = new Dictionary<string, uint>(StringComparer.Ordinal);
        if (file.U32(optional + 108) < 1)
        {
            return exports;
        }

        var directoryRva = file.U32(optional + 112);
        var directorySize = file.U32(optional + 116);
        if (directoryRva == 0)
        {
            return exports;
        }

        var directory = FileOffset(sections, directoryRva);
        if (directory + ExportDirectorySize > file.Length)
        {
            throw new PeFormatException("export 디렉터리가 잘렸습니다");
        }

        var nameCount = file.U32(directory + 24);
        var functions = FileOffset(sections, file.U32(directory + 28));
        var names = FileOffset(sections, file.U32(directory + 32));
        var ordinals = FileOffset(sections, file.U32(directory + 36));
        var functionCount = file.U32(directory + 20);
        for (var index = 0; index < nameCount; index++)
        {
            var ordinal = file.U16(ordinals + (index * 2L));
            if (ordinal >= functionCount)
            {
                throw new PeFormatException("서수가 함수 수를 넘었습니다");
            }

            var position = file.U32(functions + (ordinal * 4L));
            var isForwarder = position >= directoryRva && position - directoryRva < directorySize;
            if (!isForwarder)
            {
                exports[file.AsciiZ(FileOffset(sections, file.U32(names + (index * 4L))))] = position;
            }
        }

        return exports;
    }

    private static long FileOffset(List<PeSection> sections, uint rva)
    {
        foreach (var section in sections)
        {
            if (section.TryMapToFile(rva, out var offset))
            {
                return offset;
            }
        }

        throw new PeFormatException("RVA가 어느 섹션에도 없습니다");
    }
}
