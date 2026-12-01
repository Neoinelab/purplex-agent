using System.Collections.Immutable;

namespace Purplex.Agent.Core.Wal;

/// <summary>CRC-32 IEEE 802.3(PIPE-001 BR-19). 새 패키지 없이 직접 계산한다.</summary>
public static class WalCrc32
{
    private const uint Polynomial = 0xEDB88320u;
    private const uint Seed = 0xFFFFFFFFu;

    private static readonly ImmutableArray<uint> Table = BuildTable();

    public static uint Compute(ReadOnlySpan<byte> bytes)
    {
        var crc = Seed;
        foreach (var value in bytes)
        {
            crc = Table[(int)((crc ^ value) & 0xFF)] ^ (crc >> 8);
        }

        return crc ^ Seed;
    }

    private static ImmutableArray<uint> BuildTable()
    {
        var builder = ImmutableArray.CreateBuilder<uint>(256);
        for (uint index = 0; index < 256; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? Polynomial ^ (value >> 1) : value >> 1;
            }

            builder.Add(value);
        }

        return builder.MoveToImmutable();
    }
}
