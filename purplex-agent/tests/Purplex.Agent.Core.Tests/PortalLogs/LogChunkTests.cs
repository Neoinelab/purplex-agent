using System.Text;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>로그 파일 조각 나누기(PORTAL-003 BR-39, BR-40).</summary>
public sealed class LogChunkTests
{
    // Scenario: PORTAL-003/S-34 조각 수는 1,572,864바이트 단위로 올림하고 빈 파일도 조각 하나이다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-34")]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(1572864, 1, 1572864)]
    [InlineData(1572865, 2, 1)]
    [InlineData(3145728, 2, 1572864)]
    [InlineData(10485760, 7, 1048576)]
    public void Split_ByteCount_GivesRoundedUpChunkCountAndLastSize(int bytes, int chunks, int lastBytes)
    {
        var split = LogChunks.Split(new byte[bytes]);

        Assert.Equal(chunks, split.Count);
        Assert.All(split, chunk => Assert.Equal(chunks, chunk.TotalChunks));
        Assert.Equal(lastBytes, split[^1].ByteCount);
        Assert.All(split.Take(split.Count - 1), chunk => Assert.Equal(1572864, chunk.ByteCount));
    }

    // Scenario: PORTAL-003/S-34 조각 수는 1,572,864바이트 단위로 올림하고 빈 파일도 조각 하나이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-34")]
    public void Split_EmptyBytes_HasOneChunkWithEmptyData()
    {
        var split = LogChunks.Split([]);

        var only = Assert.Single(split);
        Assert.Equal(string.Empty, only.ChunkData);
        Assert.Equal(0, only.ChunkIndex);
    }

    // Scenario: PORTAL-003/S-35 조각의 chunkData를 풀어 chunkIndex 순서로 이으면 원래 바이트이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-35")]
    public void Split_ThenDecodeAndConcatenate_RestoresOriginalBytes()
    {
        var original = LogSamples.Pattern(3500000, 256);

        var split = LogChunks.Split(original);

        Assert.Equal([0, 1, 2], split.Select(chunk => chunk.ChunkIndex));
        Assert.All(split, chunk => Assert.Equal(3, chunk.TotalChunks));
        Assert.All(split, chunk => Assert.DoesNotContain('\n', chunk.ChunkData));
        Assert.All(split, chunk => Assert.Equal(chunk.ChunkData, Convert.ToBase64String(Convert.FromBase64String(chunk.ChunkData))));
        var joined = split.SelectMany(chunk => Convert.FromBase64String(chunk.ChunkData)).ToArray();
        Assert.Equal(original, joined);
    }

    // Scenario: PORTAL-003/S-35 조각의 chunkData를 풀어 chunkIndex 순서로 이으면 원래 바이트이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-35")]
    public void Split_SmallLine_GivesFixtureBase64()
    {
        var split = LogChunks.Split(Encoding.UTF8.GetBytes("line-1\n"));

        Assert.Equal("bGluZS0xCg==", Assert.Single(split).ChunkData);
    }
}
