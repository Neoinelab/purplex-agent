using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>
/// 열린 세션 안에서 우리 공급자·하위 계층·필터를 만들고 지우고 읽는다. 공급자 GUID가 우리 것이 아닌 객체는 건드리지 않는다(BR-16).
/// 트랜잭션은 호출하는 쪽이 정한다.
/// </summary>
internal sealed unsafe class OwnObjectStore
{
    private readonly FilterEngineHandle _handle;
    private readonly PlatformFilterIdentity _identity;
    private readonly FilterRecordWriter _writer;

    public OwnObjectStore(FilterEngineHandle handle, PlatformFilterIdentity identity, FilterRecordWriter writer)
    {
        _handle = handle;
        _identity = identity;
        _writer = writer;
    }

    public bool ProviderExists(PlatformFilterStep step)
    {
        var code = FilterNativeMethods.FwpmProviderGetByKey0(_handle, _identity.ProviderKey, out var found);
        return Found(code, FilterNativeValues.ProviderNotFound, step) && Release(found);
    }

    public bool SublayerExists(PlatformFilterStep step)
    {
        var code = FilterNativeMethods.FwpmSubLayerGetByKey0(_handle, _identity.SublayerKey, out var found);
        return Found(code, FilterNativeValues.SublayerNotFound, step) && Release(found);
    }

    public bool IsProviderPersistent()
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmProviderGetByKey0(_handle, _identity.ProviderKey, out var found), PlatformFilterStep.ReadFilters);
        var persistent = (((ProviderRecord*)found)->Flags & FilterNativeValues.PersistentFlag) != 0;
        FilterNativeMethods.FwpmFreeMemory0(ref found);
        return persistent;
    }

    public bool IsSublayerPersistent()
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmSubLayerGetByKey0(_handle, _identity.SublayerKey, out var found), PlatformFilterStep.ReadFilters);
        var persistent = (((SublayerRecord*)found)->Flags & FilterNativeValues.PersistentFlag) != 0;
        FilterNativeMethods.FwpmFreeMemory0(ref found);
        return persistent;
    }

    public void EnsureProvider()
    {
        if (ProviderExists(PlatformFilterStep.CreateProvider))
        {
            return;
        }

        using var scope = new NativeScope();
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmProviderAdd0(_handle, _writer.Provider(scope), 0), PlatformFilterStep.CreateProvider);
    }

    public void EnsureSublayer()
    {
        if (SublayerExists(PlatformFilterStep.CreateSublayer))
        {
            return;
        }

        using var scope = new NativeScope();
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmSubLayerAdd0(_handle, _writer.Sublayer(scope), 0), PlatformFilterStep.CreateSublayer);
    }

    /// <summary>우리 필터를 어느 계층·하위 계층에 있든 모두 지우고 지운 수를 돌려준다(BR-15 3단계).</summary>
    public EngineCounts DeleteOwnFilters()
    {
        var items = OwnFilterEnumerator.List(_handle, _identity.ProviderKey, PlatformFilterStep.DeleteOldFilters);
        foreach (var item in items)
        {
            FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmFilterDeleteByKey0(_handle, item.Filter.Key), PlatformFilterStep.DeleteOldFilters);
        }

        return new EngineCounts(items.Count(item => !item.IsAudit), items.Count(item => item.IsAudit));
    }

    /// <param name="filter">더할 필터.</param>
    /// <param name="sublayerOverride">시험이 Windows가 거부하는 하위 계층을 일부러 줄 때만 쓴다.</param>
    public void AddFilter(PlannedFilter filter, Guid? sublayerOverride = null)
    {
        using var scope = new NativeScope();
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmFilterAdd0(_handle, _writer.Filter(filter, scope, sublayerOverride), 0, out _), PlatformFilterStep.AddFilter);
    }

    /// <summary>하위 계층을 지운다. 있었으면 참.</summary>
    public bool DeleteSublayer()
    {
        if (!SublayerExists(PlatformFilterStep.DeleteSublayer))
        {
            return false;
        }

        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmSubLayerDeleteByKey0(_handle, _identity.SublayerKey), PlatformFilterStep.DeleteSublayer);
        return true;
    }

    /// <summary>공급자를 지운다. 있었으면 참.</summary>
    public bool DeleteProvider()
    {
        if (!ProviderExists(PlatformFilterStep.DeleteProvider))
        {
            return false;
        }

        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmProviderDeleteByKey0(_handle, _identity.ProviderKey), PlatformFilterStep.DeleteProvider);
        return true;
    }

    public IReadOnlyList<OwnFilterItem> ListFilters() =>
        OwnFilterEnumerator.List(_handle, _identity.ProviderKey, PlatformFilterStep.ReadFilters);

    /// <summary>GetByKey 결과를 "있음/없음"으로 바꾼다. 없음 코드가 아닌 실패는 단계 실패다.</summary>
    private static bool Found(uint code, uint notFoundCode, PlatformFilterStep step)
    {
        if (code == notFoundCode)
        {
            return false;
        }

        FilterEngineException.ThrowIfFailed(code, step);
        return true;
    }

    private static bool Release(nint found)
    {
        FilterNativeMethods.FwpmFreeMemory0(ref found);
        return true;
    }
}
