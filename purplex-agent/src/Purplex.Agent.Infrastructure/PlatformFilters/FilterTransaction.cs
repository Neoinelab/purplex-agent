using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>필터 엔진 트랜잭션. 커밋하지 않고 닫으면 취소해서 Windows가 모든 변경을 되돌리게 한다(BR-15).</summary>
internal sealed class FilterTransaction : IDisposable
{
    private readonly FilterEngineHandle _handle;
    private bool _finished;

    private FilterTransaction(FilterEngineHandle handle)
    {
        _handle = handle;
    }

    public static FilterTransaction Begin(FilterEngineHandle handle)
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmTransactionBegin0(handle, 0), PlatformFilterStep.BeginTransaction);
        return new FilterTransaction(handle);
    }

    public void Commit()
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmTransactionCommit0(_handle), PlatformFilterStep.Commit);
        _finished = true;
    }

    public void Dispose()
    {
        if (!_finished)
        {
            _finished = true;
            _ = FilterNativeMethods.FwpmTransactionAbort0(_handle);
        }
    }
}
