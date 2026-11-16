using System.Buffers.Binary;
using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

public sealed class SharedRuleDocumentWriterTests
{
    private static readonly SharedRuleSlotSettings Slot = new(1, 65536);

    private static byte[] DocumentA => Encoding.UTF8.GetBytes("{\"doc\":\"A\"}");

    private static byte[] DocumentB => Encoding.UTF8.GetBytes("{\"doc\":\"B-longer\"}");

    private static SharedRuleDocumentWriter WriterOver(FakeSharedRuleWindow window) => new(window, window, Slot);

    // Scenario: LDAP-001/S-07 에이전트는 문서, 칸 정보, 일련번호, 알림 순서로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-07")]
    public void Write_DocumentOnSequenceFour_WritesDocumentInfoSequenceThenNotify()
    {
        var window = FakeSharedRuleWindow.WithSequence(4);
        var writer = WriterOver(window);

        var result = writer.Write(DocumentA);

        Assert.True(result.Succeeded);
        Assert.Equal(["doc:1", "info:1", "interval", "seq:5", "notify"], window.Steps);
        Assert.Equal(window.Slice(SharedRuleLayout.SlotInfoOffset(0), 32), new byte[32]);
        Assert.Equal(DocumentA, window.Document(1, DocumentA.Length));
    }

    // Scenario: LDAP-001/S-07 에이전트는 문서, 칸 정보, 일련번호, 알림 순서로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-07")]
    public void Write_DocumentOnSequenceFour_LeavesCurrentSlotUntouched()
    {
        var window = FakeSharedRuleWindow.WithSequence(4);
        "OLD-DOCUMENT"u8.CopyTo(window.Memory.AsSpan(SharedRuleLayout.DocumentOffset(0)));
        var slotZeroBefore = window.Document(0, 1024);
        var writer = WriterOver(window);

        writer.Write(DocumentA);

        Assert.Equal(slotZeroBefore, window.Document(0, 1024));
    }

    // Scenario: LDAP-001/S-08 쓰는 도중 실패하면 머리말이 그대로이고 다음 쓰기가 성공한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-08")]
    [InlineData("doc")]
    [InlineData("info")]
    public void Write_FailsMidway_KeepsHeaderAndNextWriteSucceeds(string failingStep)
    {
        var window = FakeSharedRuleWindow.WithSequence(4);
        window.FailOnceAt(failingStep);
        var writer = WriterOver(window);

        var first = writer.Write(DocumentA);
        var stepsAfterFailure = window.Steps.ToList();
        var second = writer.Write(DocumentB);

        Assert.False(first.Succeeded);
        Assert.DoesNotContain("notify", stepsAfterFailure);
        Assert.DoesNotContain(stepsAfterFailure, step => step.StartsWith("seq:", StringComparison.Ordinal));
        Assert.True(second.Succeeded);
        Assert.Equal(5UL, second.Sequence);
        Assert.Equal(5UL, window.ReadSequence());
        Assert.Equal(DocumentB, window.Document(1, DocumentB.Length));
    }

    // Scenario: LDAP-001/S-09 칸 크기를 넘는 문서는 쓰지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-09")]
    public void Write_DocumentExactlyAtLimit_Succeeds()
    {
        var window = FakeSharedRuleWindow.WithSequence(4);

        var result = WriterOver(window).Write(new byte[1048576]);

        Assert.True(result.Succeeded);
        Assert.Equal(5UL, window.ReadSequence());
    }

    // Scenario: LDAP-001/S-09 칸 크기를 넘는 문서는 쓰지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-09")]
    public void Write_DocumentOneByteOverLimit_IsRefusedWithSizeMessage()
    {
        var window = FakeSharedRuleWindow.WithSequence(4);

        var result = WriterOver(window).Write(new byte[1048577]);

        Assert.False(result.Succeeded);
        Assert.Equal("후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)", result.Error);
        Assert.Equal(4UL, window.ReadSequence());
    }

    // Scenario: LDAP-001/S-10 기존 메모리를 이어서 쓸지 머리말로 판단한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-10")]
    public void Write_FreshZeroedMemory_InitializesHeaderAndWritesSequenceOneToSlotOne()
    {
        var window = new FakeSharedRuleWindow();

        var result = WriterOver(window).Write(DocumentA);

        Assert.True(result.Succeeded);
        Assert.Equal(1UL, window.ReadSequence());
        Assert.Equal("PXRULMEM", Encoding.ASCII.GetString(window.Slice(0, 8)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(window.Slice(8, 4)));
        Assert.Equal(1048576u, BinaryPrimitives.ReadUInt32LittleEndian(window.Slice(12, 4)));
        Assert.Equal(DocumentA, window.Document(1, DocumentA.Length));
    }

    // Scenario: LDAP-001/S-10 기존 메모리를 이어서 쓸지 머리말로 판단한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-10")]
    public void Write_ExistingSequenceFive_ContinuesWithSixOnSlotZero()
    {
        var window = FakeSharedRuleWindow.WithSequence(5);

        var result = WriterOver(window).Write(DocumentA);

        Assert.True(result.Succeeded);
        Assert.Equal(6UL, result.Sequence);
        Assert.Equal(6UL, window.ReadSequence());
        Assert.Equal(DocumentA, window.Document(0, DocumentA.Length));
    }

    // Scenario: LDAP-001/S-10 기존 메모리를 이어서 쓸지 머리말로 판단한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-10")]
    [InlineData("identifier")]
    [InlineData("version")]
    public void Write_ForeignHeader_RefusesWithoutWriting(string brokenField)
    {
        var window = FakeSharedRuleWindow.WithSequence(5);
        if (brokenField == "identifier")
        {
            "XXRULMEM"u8.CopyTo(window.Memory);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(window.Memory.AsSpan(8), 2);
        }

        var before = window.Slice(0, SharedRuleLayout.TotalSize);

        var result = WriterOver(window).Write(DocumentA);

        Assert.False(result.Succeeded);
        Assert.Equal($"공유 메모리 형식이 다릅니다 ({window.Name})", result.Error);
        Assert.Equal(before, window.Slice(0, SharedRuleLayout.TotalSize));
    }

    // Scenario: LDAP-001/S-89 겹친 쓰기는 차례로 일어난다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-89")]
    public async Task Write_TwoThreadsAtOnce_RunsFourStepsOfOneBeforeTheOther()
    {
        using var window = FakeSharedRuleWindow.WithSequence(4);
        window.PauseFirstDocumentWrite();
        var writer = WriterOver(window);

        var firstTask = Task.Run(() => writer.Write(DocumentA));
        Assert.True(window.EnteredFirstDocumentWrite.Wait(TimeSpan.FromSeconds(5)));
        var secondTask = Task.Run(() => writer.Write(DocumentB));
        await Task.Delay(300);
        window.Release();
        await Task.WhenAll(firstTask, secondTask).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["doc:1", "info:1", "interval", "seq:5", "notify", "doc:0", "info:0", "interval", "seq:6", "notify"], window.Steps);
        Assert.Equal(6UL, window.ReadSequence());
    }

    private sealed class FailingSignal : IRuleChangeSignal
    {
        public void Notify() => throw new IOException("변경 알림을 켜지 못했습니다 (오류 6)");
    }

    // Scenario: LDAP-001/S-99 일련번호를 공개한 뒤 알림만 실패하면 쓰기는 성공이고 경고를 돌려준다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-99")]
    public void Write_OnlyNotificationFailsAfterPublish_SucceedsWithWarning()
    {
        using var window = FakeSharedRuleWindow.WithSequence(4);
        var writer = new SharedRuleDocumentWriter(window, new FailingSignal(), Slot);

        var result = writer.Write(DocumentA);

        Assert.True(result.Succeeded);
        Assert.Equal(5UL, result.Sequence);
        Assert.Equal("변경 알림을 켜지 못했습니다 (오류 6)", result.Warning);
        Assert.Equal(DocumentA, window.Document(1, DocumentA.Length));
    }
}
