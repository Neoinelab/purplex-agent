using System.Buffers.Binary;
using System.Text;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>쓰기 단계가 일어난 순서를 기록하는 공유 메모리 대역. 지정한 단계에서 한 번 실패하거나 멈출 수 있다.</summary>
public sealed class FakeSharedRuleWindow : ISharedRuleWindow, IRuleChangeSignal, IDisposable
{
    private readonly object _gate = new();
    private readonly List<string> _log = [];
    private string? _failOnceAt;
    private ManualResetEventSlim? _pauseGate;
    private bool _pauseArmed;

    public FakeSharedRuleWindow()
    {
        Memory = new byte[SharedRuleLayout.TotalSize];
    }

    public byte[] Memory { get; }

    public string Name => @"Fake\PurplexLdapRules";

    public int Length => Memory.Length;

    /// <summary>첫 문서 쓰기가 시작되면 켜진다(멈춤 시험용).</summary>
    public ManualResetEventSlim EnteredFirstDocumentWrite { get; } = new(false);

    /// <summary>"doc:1", "info:1", "interval", "seq:5", "notify" 같은 단계 이름을 일어난 순서로 돌려준다. 이어진 같은 단계는 하나로 합친다.</summary>
    public IReadOnlyList<string> Steps
    {
        get
        {
            lock (_gate)
            {
                return _log.Where((step, index) => index == 0 || step != _log[index - 1]).ToList();
            }
        }
    }

    public static FakeSharedRuleWindow WithSequence(ulong sequence)
    {
        var window = new FakeSharedRuleWindow();
        Encoding.ASCII.GetBytes("PXRULMEM").CopyTo(window.Memory, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(window.Memory.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(window.Memory.AsSpan(12), SharedRuleLayout.SlotCapacity);
        BinaryPrimitives.WriteUInt64LittleEndian(window.Memory.AsSpan(16), sequence);
        return window;
    }

    /// <summary>"doc", "info" 중 한 단계에서 다음 한 번만 IOException을 던지게 한다.</summary>
    public void FailOnceAt(string stepKind) => _failOnceAt = stepKind;

    /// <summary>첫 문서 쓰기에서 <see cref="Release"/>가 불릴 때까지 멈춘다.</summary>
    public void PauseFirstDocumentWrite()
    {
        _pauseGate = new ManualResetEventSlim(false);
        _pauseArmed = true;
    }

    public void Dispose()
    {
        _pauseGate?.Dispose();
        EnteredFirstDocumentWrite.Dispose();
    }

    public void Release() => _pauseGate?.Set();

    public byte[] Slice(int offset, int length) => Memory.AsSpan(offset, length).ToArray();

    public byte[] Document(int slot, int length) => Slice(SharedRuleLayout.DocumentOffset(slot), length);

    public void Read(int offset, Span<byte> destination) => Memory.AsSpan(offset, destination.Length).CopyTo(destination);

    public void Write(int offset, ReadOnlySpan<byte> source)
    {
        var kind = Classify(offset);
        if (_failOnceAt is not null && kind.StartsWith(_failOnceAt + ":", StringComparison.Ordinal))
        {
            _failOnceAt = null;
            throw new IOException($"Fake 실패: {kind}");
        }

        source.CopyTo(Memory.AsSpan(offset));
        Record(kind);
        if (kind.StartsWith("doc", StringComparison.Ordinal) && _pauseArmed && _pauseGate is { } gate)
        {
            _pauseArmed = false;
            EnteredFirstDocumentWrite.Set();
            gate.Wait(TimeSpan.FromSeconds(10));
        }
    }

    public ulong ReadSequence() => BinaryPrimitives.ReadUInt64LittleEndian(Memory.AsSpan(16));

    public void PublishSequence(ulong sequence)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(Memory.AsSpan(16), sequence);
        Record($"seq:{sequence}");
    }

    public void Notify() => Record("notify");

    private static string Classify(int offset)
    {
        for (var slot = 0; slot < 2; slot++)
        {
            var start = SharedRuleLayout.DocumentOffset(slot);
            if (offset >= start && offset < start + SharedRuleLayout.SlotCapacity)
            {
                return $"doc:{slot}";
            }

            var info = SharedRuleLayout.SlotInfoOffset(slot);
            if (offset >= info && offset < info + 32)
            {
                return $"info:{slot}";
            }
        }

        // 머리말 +24의 보고 주기 자리(LDAP-005 BR-6). 처음 만들 때의 식별자 쓰기(위치 0)와 구분한다.
        return offset == 24 ? "interval" : "header";
    }

    private void Record(string step)
    {
        lock (_gate)
        {
            _log.Add(step);
        }
    }
}
