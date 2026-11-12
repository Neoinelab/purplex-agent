using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>열린 Windows 필터 엔진 세션. 닫으면 동적 세션의 객체는 함께 사라진다.</summary>
internal sealed class FilterEngineHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public FilterEngineHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => FilterNativeMethods.FwpmEngineClose0(handle) == 0;
}
