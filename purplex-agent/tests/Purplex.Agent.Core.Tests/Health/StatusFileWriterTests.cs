using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Health;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 상태 파일 쓰기(HEALTH-001 BR-28, BR-30, 4.7절 H5). 계약(Infrastructure.Health): <c>AgentStatusFile(string path) : IAgentStatusFile</c>는
/// 같은 폴더의 임시 파일에 다 쓰고 내려 쓴 뒤 이름을 바꿔 통째로 바꾼다. 쓰지 못하면 임시 파일을 지우고 예외를 그대로 던진다.
/// </summary>
public sealed class StatusFileWriterTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: HEALTH-001/S-35 상태 파일은 임시 파일을 거쳐 통째로 바뀐다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-35")]
    public void Replace_ContentFailsMidway_KeepsPreviousFileAndLeavesNoTemporaryFile()
    {
        var folder = _temp.CreateDirectory("programdata");
        var path = Path.Combine(folder, "agent-status.json");
        var file = new AgentStatusFile(path);
        var previous = HealthSamples.FileBytes("agent-status-running.json");
        file.Replace(new MemoryStream(previous));

        var failure = Record.Exception(() => file.Replace(new BrokenStream(HealthSamples.FileBytes("agent-status-fail.json"), 40)));

        Assert.IsType<IOException>(failure);
        Assert.Equal(previous, File.ReadAllBytes(path));
        Assert.Equal(["agent-status.json"], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    // Scenario: HEALTH-001/S-35 상태 파일은 임시 파일을 거쳐 통째로 바뀐다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-35")]
    public void Replace_Twice_LeavesOnlyLatestContentAndNoTemporaryFile()
    {
        var folder = _temp.CreateDirectory("programdata");
        var path = Path.Combine(folder, "agent-status.json");
        var file = new AgentStatusFile(path);

        file.Replace(new MemoryStream(HealthSamples.FileBytes("agent-status-fail.json")));
        file.Replace(new MemoryStream(HealthSamples.FileBytes("agent-status-running.json")));

        Assert.Equal(path, file.Path);
        Assert.Equal(HealthSamples.FileBytes("agent-status-running.json"), File.ReadAllBytes(path));
        Assert.Equal(["agent-status.json"], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    // Scenario: HEALTH-001/S-36 상태 파일 쓰기 실패는 성공할 때까지 경고를 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-36")]
    public async Task RunAsync_WriteFailsFailsSucceedsFails_WarnsAtZeroAndNinetyOnly()
    {
        var rig = new HealthRoundRig();
        foreach (var failure in new Exception?[] { new IOException("a"), new IOException("b"), null, new IOException("c") })
        {
            rig.File.FailNext.Enqueue(failure);
        }

        var round = rig.Create();
        foreach (var second in new[] { 0, 30, 60, 90 })
        {
            await rig.RunAt(round, second);
        }

        var line = $"상태 파일을 쓰지 못했습니다: {rig.File.Path} (IOException)";
        Assert.Equal([line, line], rig.Log.Warnings);
        Assert.Empty(rig.Reasons.Current);
        Assert.Single(rig.File.Written);
    }

    /// <summary>앞의 <c>limit</c>바이트만 읽히고 그 뒤 읽기는 IOException을 던지는 스트림. "다 쓰기 전에 실패"를 흉내 낸다.</summary>
    private sealed class BrokenStream(byte[] content, int limit) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => content.Length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= limit)
            {
                throw new IOException("쓰는 도중 실패 흉내");
            }

            var size = Math.Min(count, limit - _position);
            Array.Copy(content, _position, buffer, offset, size);
            _position += size;
            return size;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
