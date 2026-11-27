namespace Purplex.Agent.Core.Portal.Logs;

public sealed record LogChunk(int ChunkIndex, int TotalChunks, string ChunkData, int ByteCount);

/// <summary>보낼 바이트를 1,572,864바이트씩 잘라 Base64 조각으로 만든다(BR-39).</summary>
public static class LogChunks
{
    public const int ChunkSize = 1572864;

    public static IReadOnlyList<LogChunk> Split(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var total = Math.Max(1, (bytes.Length + ChunkSize - 1) / ChunkSize);
        var chunks = new List<LogChunk>(total);
        for (var index = 0; index < total; index++)
        {
            var start = index * ChunkSize;
            var count = Math.Min(ChunkSize, bytes.Length - start);
            chunks.Add(new LogChunk(index, total, Convert.ToBase64String(bytes, start, count), count));
        }

        return chunks;
    }
}
