using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>열린 필터 엔진 세션 하나. 직접 연 것이면 닫을 때 세션을 닫고, 빌려 온 것이면 그대로 둔다.</summary>
internal sealed class FilterSession : IDisposable
{
    private readonly bool _owns;

    private FilterSession(FilterEngineHandle handle, bool owns)
    {
        Handle = handle;
        _owns = owns;
    }

    public FilterEngineHandle Handle { get; }

    /// <summary>새 세션을 연다. 트랜잭션 대기는 10,000ms(BR-18). 동적 세션은 닫으면 만든 객체가 모두 사라진다.</summary>
    public static FilterSession OpenNew(bool dynamic)
    {
        using var scope = new NativeScope();
        var session = scope.Store(new SessionRecord
        {
            Flags = dynamic ? FilterNativeValues.SessionFlagDynamic : 0,
            TransactionWaitMilliseconds = FilterNativeValues.TransactionWaitMilliseconds,
        });
        var code = FilterNativeMethods.FwpmEngineOpen0(0, FilterNativeValues.AuthnDefault, 0, session, out var handle);
        if (code != 0)
        {
            handle.Dispose();
            throw new FilterEngineException(PlatformFilterStep.OpenEngine, code);
        }

        return new FilterSession(handle, owns: true);
    }

    public static FilterSession Borrow(FilterEngineHandle handle) => new(handle, owns: false);

    public void Dispose()
    {
        if (_owns)
        {
            Handle.Dispose();
        }
    }
}

/// <summary>엔진 연산이 쓸 세션을 내준다. 운영은 연산마다 새로 열고(BR-18), 시험은 열어 둔 동적 세션을 빌려 준다.</summary>
internal interface ISessionSource
{
    FilterSession Open();
}

/// <summary>연산마다 영구 세션을 새로 연다.</summary>
internal sealed class PersistentSessionSource : ISessionSource
{
    public FilterSession Open() => FilterSession.OpenNew(dynamic: false);
}

/// <summary>이미 열린 세션을 빌려 준다.</summary>
internal sealed class SharedSessionSource : ISessionSource
{
    private readonly FilterEngineHandle _handle;

    public SharedSessionSource(FilterEngineHandle handle)
    {
        _handle = handle;
    }

    public FilterSession Open() => FilterSession.Borrow(_handle);
}
