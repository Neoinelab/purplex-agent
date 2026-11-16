using System.Buffers.Binary;
using System.Globalization;

namespace Purplex.Agent.Core.SharedMemory;

/// <summary>
/// 문서, 칸 정보, 일련번호, 알림 순서로 쓴다(BR-5). 일련번호가 마지막에 공개되므로 중간에 실패해도 DLL은 이전 문서를 읽는다.
/// 쓰기는 한 번에 하나만 일어난다(BR-9).
/// </summary>
public sealed class SharedRuleDocumentWriter : ISharedRuleWriter
{
    private readonly object _gate = new();
    private readonly ISharedRuleWindow _window;
    private readonly IRuleChangeSignal _signal;
    private readonly SharedRuleSlotSettings _settings;

    public SharedRuleDocumentWriter(ISharedRuleWindow window, IRuleChangeSignal signal, SharedRuleSlotSettings settings)
    {
        _window = window;
        _signal = signal;
        _settings = settings;
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document)
    {
        if (document.Length > SharedRuleLayout.SlotCapacity)
        {
            var size = document.Length.ToString(CultureInfo.InvariantCulture);
            return Failed($"후킹 설정 문서: 크기가 상한 {SharedRuleLayout.SlotCapacity}바이트를 넘었습니다 ({size}바이트)");
        }

        lock (_gate)
        {
            try
            {
                return WriteLocked(document);
            }
            catch (IOException exception)
            {
                return Failed(exception.Message);
            }
        }
    }

    private static SharedRuleWriteResult Failed(string error) => new(false, 0, error);

    private SharedRuleWriteResult WriteLocked(ReadOnlySpan<byte> document)
    {
        var headerError = SharedRuleHeader.Prepare(_window);
        if (headerError is not null)
        {
            return Failed(headerError);
        }

        var sequence = _window.ReadSequence() + 1;
        var slot = (int)(sequence % SharedRuleLayout.SlotCount);
        _window.Write(SharedRuleLayout.DocumentOffset(slot), document);
        _window.Write(SharedRuleLayout.SlotInfoOffset(slot), SlotInfo(sequence, document));
        _window.Write(SharedRuleLayout.ReportIntervalOffset, ReportInterval());
        _window.PublishSequence(sequence);
        return new SharedRuleWriteResult(true, sequence, null) { Warning = NotifyOrWarn() };
    }

    // 일련번호가 이미 공개됐으므로 DLL은 확인 주기 안에 새 문서를 읽는다. 실패로 돌려주면 성공한 쓰기를 되돌리게 되어 알림 실패만 경고로 알린다.
    private string? NotifyOrWarn()
    {
        try
        {
            _signal.Notify();
            return null;
        }
        catch (IOException exception)
        {
            return exception.Message;
        }
    }

    private byte[] ReportInterval()
    {
        var bytes = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)_settings.CounterReportIntervalSec);
        return bytes;
    }

    private byte[] SlotInfo(ulong sequence, ReadOnlySpan<byte> document)
    {
        var info = new byte[SharedRuleLayout.SlotInfoSize];
        BinaryPrimitives.WriteUInt64LittleEndian(info.AsSpan(0), sequence);
        BinaryPrimitives.WriteUInt64LittleEndian(info.AsSpan(8), (ulong)document.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(info.AsSpan(16), Fnv1a64.Compute(document));
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(24), _settings.CheckIntervalSec);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(28), _settings.EventQueueMaxLines);
        return info;
    }
}
