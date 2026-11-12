using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows 필터 엔진(fwpuclnt.dll) 호출 선언. P/Invoke는 이 파일에만 둔다. 구조체 포인터는 <see cref="NativeScope"/>가 만든 메모리 주소다.</summary>
internal static partial class FilterNativeMethods
{
    // metrics:allow-params FwpmEngineOpen0의 OS 시그니처가 인자 5개다
    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmEngineOpen0(nint serverName, uint authnService, nint authIdentity, nint session, out FilterEngineHandle engine);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmEngineClose0(nint engine);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmTransactionBegin0(FilterEngineHandle engine, uint flags);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmTransactionCommit0(FilterEngineHandle engine);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmTransactionAbort0(FilterEngineHandle engine);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmProviderAdd0(FilterEngineHandle engine, nint provider, nint descriptor);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmProviderGetByKey0(FilterEngineHandle engine, in Guid key, out nint provider);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmProviderDeleteByKey0(FilterEngineHandle engine, in Guid key);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmSubLayerAdd0(FilterEngineHandle engine, nint sublayer, nint descriptor);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmSubLayerGetByKey0(FilterEngineHandle engine, in Guid key, out nint sublayer);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmSubLayerDeleteByKey0(FilterEngineHandle engine, in Guid key);

    // metrics:allow-params FwpmFilterAdd0의 OS 시그니처가 인자 4개다
    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmFilterAdd0(FilterEngineHandle engine, nint filter, nint descriptor, out ulong filterId);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmFilterDeleteByKey0(FilterEngineHandle engine, in Guid key);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmFilterCreateEnumHandle0(FilterEngineHandle engine, nint template, out nint enumHandle);

    // metrics:allow-params FwpmFilterEnum0의 OS 시그니처가 인자 5개다
    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmFilterEnum0(FilterEngineHandle engine, nint enumHandle, uint requested, out nint entries, out uint returned);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial uint FwpmFilterDestroyEnumHandle0(FilterEngineHandle engine, nint enumHandle);

    [LibraryImport("fwpuclnt.dll")]
    internal static partial void FwpmFreeMemory0(ref nint memory);
}
