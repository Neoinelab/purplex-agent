using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Communication.SharedMemory;

/// <summary>
/// 처음 쓸 때 공유 메모리를 연다. 등록만으로는 전역 객체가 생기지 않게 하려는 것이다(BR-94).
/// 열지 못하면 BR-17 문구를 쓰기 결과의 오류로 돌려주고, 다음 쓰기에서 다시 연다.
/// </summary>
public sealed class LazySharedRuleWriter : ISharedRuleWriter, IHookDebugTarget, IDisposable
{
    private readonly object _gate = new();
    private readonly ChannelProfile _profile;
    private readonly SharedRuleSlotSettings _settings;
    private SharedRuleWriter? _opened;
    private bool _disposed;

    public LazySharedRuleWriter(ChannelProfile profile, SharedRuleSlotSettings settings)
    {
        _profile = profile;
        _settings = settings;
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document)
    {
        SharedRuleWriter writer;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            try
            {
                _opened ??= SharedRuleWriter.Open(_profile, _settings);
            }
            catch (ChannelOpenException failure)
            {
                return new SharedRuleWriteResult(false, 0, failure.Message);
            }

            writer = _opened;
        }

        return writer.Write(document);
    }

    /// <summary>아직 열지 않은 메모리는 열지 않는다. 다음 쓰기가 표시를 적는다(DIAG-001 BR-4).</summary>
    public void PublishDebugFlag()
    {
        lock (_gate)
        {
            _opened?.PublishDebugFlag();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _opened?.Dispose();
            _opened = null;
        }
    }
}
