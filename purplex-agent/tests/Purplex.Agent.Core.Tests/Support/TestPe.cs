using System.Buffers.Binary;
using System.Text;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>시험이 정하는 PE 모양. 이미지 크기와 실행 가능 섹션의 범위(RVA)를 고른다.</summary>
internal sealed record TestPeLayout
{
    public uint ImageSize { get; init; } = 0x10000;

    public uint TimeDateStamp { get; init; } = 0x5F3E2D1C;

    public uint CheckSum { get; init; } = 0x0036A1B2;

    public uint ExecutableStart { get; init; } = 0x1000;

    public uint ExecutableEnd { get; init; } = 0x5000;
}

/// <summary>
/// 시험용 작은 64비트 PE 바이트를 만든다. export 표는 파일 오프셋과 RVA가 다른 섹션(.edata, RVA 0x8000, 파일 0x400)에 둬서
/// 해석기가 섹션 표로 RVA를 파일 위치로 바꾸는지도 확인한다.
/// </summary>
internal static class TestPe
{
    private const int NewHeaderOffset = 0x80;
    private const int OptionalHeaderOffset = NewHeaderOffset + 24;
    private const int SectionTableOffset = OptionalHeaderOffset + 240;
    private const uint ExportRva = 0x8000;
    private const int ExportFileOffset = 0x400;

    public static byte[] Build(IReadOnlyDictionary<string, uint> exports, TestPeLayout? layout = null)
    {
        var shape = layout ?? new TestPeLayout();
        var data = ExportData(exports);
        var file = new byte[ExportFileOffset + data.Length];
        WriteHeaders(file, shape, data.Length, exports.Count);
        data.CopyTo(file, ExportFileOffset);
        return file;
    }

    /// <summary>머리말은 64비트 배치 그대로 두고 Machine과 Magic만 32비트 값으로 바꾼다.</summary>
    public static byte[] Build32Bit(IReadOnlyDictionary<string, uint> exports)
    {
        var file = Build(exports);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(NewHeaderOffset + 4), 0x014C);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(OptionalHeaderOffset), 0x010B);
        return file;
    }

    /// <summary>export 표가 시작하기 전(0x200바이트)에서 자른다.</summary>
    public static byte[] Truncated(IReadOnlyDictionary<string, uint> exports) => Build(exports)[..0x200];

    public static byte[] WithWrongSignature(IReadOnlyDictionary<string, uint> exports)
    {
        var file = Build(exports);
        file[NewHeaderOffset] = (byte)'X';
        file[NewHeaderOffset + 1] = (byte)'X';
        return file;
    }

    private static byte[] ExportData(IReadOnlyDictionary<string, uint> exports)
    {
        var sorted = exports.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
        var count = sorted.Count;
        var tablesLength = 40 + (count * 4) + (count * 4) + (count * 2);
        var strings = new List<byte>(Encoding.ASCII.GetBytes("ntdsai.dll\0"));
        var nameRvas = new List<uint>();
        foreach (var pair in sorted)
        {
            nameRvas.Add(ExportRva + (uint)tablesLength + (uint)strings.Count);
            strings.AddRange(Encoding.ASCII.GetBytes(pair.Key + "\0"));
        }

        var data = new byte[tablesLength + strings.Count];
        var span = data.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..], ExportRva + (uint)tablesLength);
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(span[20..], (uint)count);
        BinaryPrimitives.WriteUInt32LittleEndian(span[24..], (uint)count);
        BinaryPrimitives.WriteUInt32LittleEndian(span[28..], ExportRva + 40);
        BinaryPrimitives.WriteUInt32LittleEndian(span[32..], ExportRva + 40 + (uint)(count * 4));
        BinaryPrimitives.WriteUInt32LittleEndian(span[36..], ExportRva + 40 + (uint)(count * 8));
        for (var index = 0; index < count; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(span[(40 + (index * 4))..], sorted[index].Value);
            BinaryPrimitives.WriteUInt32LittleEndian(span[(40 + (count * 4) + (index * 4))..], nameRvas[index]);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(40 + (count * 8) + (index * 2))..], (ushort)index);
        }

        strings.CopyTo(data, tablesLength);
        return data;
    }

    private static void WriteHeaders(byte[] file, TestPeLayout layout, int exportLength, int exportCount)
    {
        var span = file.AsSpan();
        span[0] = (byte)'M';
        span[1] = (byte)'Z';
        BinaryPrimitives.WriteInt32LittleEndian(span[0x3C..], NewHeaderOffset);
        Encoding.ASCII.GetBytes("PE\0\0").CopyTo(span[NewHeaderOffset..]);
        BinaryPrimitives.WriteUInt16LittleEndian(span[(NewHeaderOffset + 4)..], 0x8664);
        BinaryPrimitives.WriteUInt16LittleEndian(span[(NewHeaderOffset + 6)..], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(NewHeaderOffset + 8)..], layout.TimeDateStamp);
        BinaryPrimitives.WriteUInt16LittleEndian(span[(NewHeaderOffset + 20)..], 240);
        BinaryPrimitives.WriteUInt16LittleEndian(span[(NewHeaderOffset + 22)..], 0x2022);
        BinaryPrimitives.WriteUInt16LittleEndian(span[OptionalHeaderOffset..], 0x020B);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 56)..], layout.ImageSize);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 60)..], ExportFileOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 64)..], layout.CheckSum);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 108)..], 16);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 112)..], exportCount == 0 ? 0 : ExportRva);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(OptionalHeaderOffset + 116)..], (uint)exportLength);
        WriteSection(span[SectionTableOffset..], ".text", (layout.ExecutableEnd - layout.ExecutableStart, layout.ExecutableStart, 0, 0), 0x60000020);
        WriteSection(span[(SectionTableOffset + 40)..], ".edata", ((uint)exportLength, ExportRva, (uint)exportLength, ExportFileOffset), 0x40000040);
    }

    private static void WriteSection(Span<byte> target, string name, (uint VirtualSize, uint Rva, uint RawSize, uint RawOffset) shape, uint flags)
    {
        Encoding.ASCII.GetBytes(name).CopyTo(target);
        BinaryPrimitives.WriteUInt32LittleEndian(target[8..], shape.VirtualSize);
        BinaryPrimitives.WriteUInt32LittleEndian(target[12..], shape.Rva);
        BinaryPrimitives.WriteUInt32LittleEndian(target[16..], shape.RawSize);
        BinaryPrimitives.WriteUInt32LittleEndian(target[20..], shape.RawOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(target[36..], flags);
    }
}
