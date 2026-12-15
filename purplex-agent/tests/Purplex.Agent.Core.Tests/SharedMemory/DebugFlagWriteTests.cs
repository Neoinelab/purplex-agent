using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

/// <summary>머리말 +28의 진단 표시(DIAG-001 BR-3, BR-4).</summary>
public sealed class DebugFlagWriteTests
{
    private const int FlagOffset = 28;

    private static readonly byte[] On = [0x01, 0x00, 0x00, 0x00];

    private static byte[] Document => Encoding.UTF8.GetBytes("{\"doc\":\"A\"}");

    // Scenario: DIAG-001/S-02 문서를 쓸 때 진단 표시는 로그 수준을 따른다
    [Fact]
    [Trait("Scenario", "DIAG-001/S-02")]
    public void Write_InDebugMode_SetsTheFlag()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536) { DebugLogging = () => true });

        writer.Write(Document);

        Assert.Equal(On, window.Slice(FlagOffset, 4));
    }

    // Scenario: DIAG-001/S-03 수준을 바꾸면 문서를 다시 쓰지 않고 진단 표시만 고친다
    [Fact]
    [Trait("Scenario", "DIAG-001/S-03")]
    public void PublishDebugFlag_AfterALevelChange_KeepsTheSequence()
    {
        var debug = false;
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536) { DebugLogging = () => debug });
        var written = writer.Write(Document);

        debug = true;
        writer.PublishDebugFlag();

        Assert.Equal(written.Sequence, window.ReadSequence());
        Assert.Equal(On, window.Slice(FlagOffset, 4));
    }
}
